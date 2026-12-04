using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using LeiriaDISIA.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Win32;

namespace LeiriaDISIA.Views;

public partial class EquipamentoAbatidoWindow : Window
{
    private List<EquipamentoAbatido> _todos = new();

    /// <summary>Lista atualmente visível na grelha (já com a pesquisa aplicada) — usada pelo
    /// "Relatório do Módulo" para o relatório refletir exatamente o que está a ser visto.</summary>
    private List<EquipamentoAbatido> _visiveis = new();

    public EquipamentoAbatidoWindow()
    {
        InitializeComponent();
        // Perfil Guest (Services/SessaoAtual.PodeEditar): acesso só de leitura a este módulo -
        // ver Services/PermissoesService.cs.
        LeiriaDISIA.Services.PermissoesService.AplicarSomenteLeituraSeGuest(BtnInserir);
        Recarregar();
    }

    private void MenuPrincipal_Click(object sender, RoutedEventArgs e) => Close();

    private void Filtro_TextChanged(object sender, TextChangedEventArgs e) => AplicarFiltro();

    private void Recarregar()
    {
        _todos = App.Db.EquipamentosAbatidos.Include(a => a.Equipamento)
            .OrderByDescending(a => a.DataAbate).ToList();
        AtualizarResumo();
        AtualizarPainelModerno();
        AplicarFiltro();
    }

    private static readonly System.Globalization.CultureInfo Pt = new("pt-PT");

    /// <summary>v16.23: cartões de resumo no topo do módulo.</summary>
    private void AtualizarResumo()
    {
        var hoje = DateTime.Today;
        TxtKpiTotal.Text = _todos.Count.ToString(Pt);
        TxtKpiAno.Text = _todos.Count(a => a.DataAbate.Year == hoje.Year).ToString(Pt);
        TxtKpiMes.Text = _todos.Count(a => a.DataAbate.Year == hoje.Year && a.DataAbate.Month == hoje.Month).ToString(Pt);
        TxtKpiMes.Rotulo = $"Abatidos em {hoje.ToString("MMMM", Pt)}";
        TxtKpiUltimo.Text = _todos.Count == 0 ? "—" : _todos.Max(a => a.DataAbate).ToString("dd-MM-yyyy", Pt);
    }

    private void AplicarFiltro()
    {
        if (TxtPesquisa == null) return;

        IEnumerable<EquipamentoAbatido> resultado = _todos;

        var termo = TxtPesquisa?.Text?.Trim();
        if (!string.IsNullOrWhiteSpace(termo))
        {
            resultado = resultado.Where(a =>
                (a.Equipamento != null && a.Equipamento.NumeroSerie.Contains(termo, StringComparison.OrdinalIgnoreCase)) ||
                (a.DescricaoEquipamento != null && a.DescricaoEquipamento.Contains(termo, StringComparison.OrdinalIgnoreCase)) ||
                (a.EscolaOuLocal != null && a.EscolaOuLocal.Contains(termo, StringComparison.OrdinalIgnoreCase)));
        }

        Grid.ItemsSource = _visiveis = resultado.ToList();
    }

    private void Inserir_Click(object sender, RoutedEventArgs e)
    {
        var janela = new EquipamentoAbatidoEditWindow((EquipamentoAbatido?)null) { Owner = this };
        janela.ShowDialog();
        if (janela.Sucesso) Recarregar();
    }

    private void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (Grid.SelectedItem is not EquipamentoAbatido abate) return;

        var janela = new EquipamentoAbatidoEditWindow(abate) { Owner = this };
        janela.ShowDialog();
        if (janela.Sucesso) Recarregar();
    }

    private void Relatorio_Click(object sender, RoutedEventArgs e)
    {
        // (1.1) O relatório do módulo reflete exatamente o que está a ser visto na grelha (pesquisa
        // aplicada), em vez da lista completa de equipamento abatido.
        if (_visiveis.Count == 0)
        {
            MessageBox.Show("Não existe equipamento abatido a corresponder ao filtro atual para incluir no relatório.",
                "Sem dados para o relatório", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "Guardar relatório de equipamento abatido",
            Filter = "Ficheiro PDF (*.pdf)|*.pdf",
            FileName = $"Lista_Equipamento_Abatido_{DateTime.Today:yyyyMMdd}.pdf"
        };
        if (dialog.ShowDialog() != true) return;

        try
        {
            var servico = new LeiriaDISIA.Services.RelatorioService(App.Db);
            servico.GerarListaEquipamentoAbatido(dialog.FileName, _visiveis.Select(a => a.Id).ToList());

            var abrir = MessageBox.Show("Relatório PDF gerado com sucesso. Deseja abri-lo agora?",
                "Concluído", MessageBoxButton.YesNo, MessageBoxImage.Information);
            if (abrir == MessageBoxResult.Yes)
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dialog.FileName) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Erro ao gerar o relatório:\n{ex.Message}", "Erro", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }


    private static readonly System.Globalization.CultureInfo PtModerno = new("pt-PT");

    /// <summary>v16.26: indicadores da coluna lateral (novo layout).</summary>
    private void AtualizarPainelModerno()
    {
        try
        {
            var anos = _todos.Select(a => a.DataAbate.Year).Distinct().OrderBy(a => a).TakeLast(6).ToList();
            ColunasAbatesAnos.Definir(anos.Select(a => (a.ToString(), (double)_todos.Count(x => x.DataAbate.Year == a))),
                destaque: anos.IndexOf(DateTime.Today.Year), cor: "vermelho");
            BarrasAbatesEstado.Definir(_todos.GroupBy(a => string.IsNullOrWhiteSpace(a.Status) ? "Sem estado" : a.Status)
                .Select(g => (g.Key, (double)g.Count(), "ambar")).OrderByDescending(g => g.Item2));
            BarrasAbatesTipo.Definir(_todos.GroupBy(a => a.Equipamento?.Tipo ?? "Não associado")
                .Select(g => (g.Key, (double)g.Count(), "roxo")).OrderByDescending(g => g.Item2).Take(8));
        }
        catch (Exception ex)
        {
            // Os indicadores laterais são informativos: uma falha não pode impedir o módulo de abrir.
            System.Diagnostics.Debug.WriteLine($"Painel lateral: {ex.Message}");
        }
    }
}
