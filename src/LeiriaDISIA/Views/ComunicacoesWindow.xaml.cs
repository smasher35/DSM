using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using LeiriaDISIA.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Win32;

namespace LeiriaDISIA.Views;

/// <summary>
/// Módulo de Comunicações: gestão de todas as ligações de fibra (e outras) existentes nos
/// jardins-escola, estejam ou não integradas na rede/gestão centralizada da DISIA.
/// </summary>
public partial class ComunicacoesWindow : Window
{
    private List<Comunicacao> _todas = new();

    /// <summary>Lista atualmente visível na grelha (já com "Apenas não integrados" e a pesquisa
    /// aplicados) — usada pelo "Relatório do Módulo" para o relatório refletir exatamente o que
    /// está a ser visto.</summary>
    private List<Comunicacao> _visiveis = new();

    public ComunicacoesWindow()
    {
        InitializeComponent();
        // Perfil Guest (Services/SessaoAtual.PodeEditar): acesso só de leitura a este módulo -
        // ver Services/PermissoesService.cs.
        LeiriaDISIA.Services.PermissoesService.AplicarSomenteLeituraSeGuest(BtnInserir);
        Recarregar();
    }

    private void MenuPrincipal_Click(object sender, RoutedEventArgs e) => Close();

    private void Filtro_TextChanged(object sender, TextChangedEventArgs e) => AplicarFiltro();

    private void ChkApenasNaoIntegrados_Changed(object sender, RoutedEventArgs e) => Recarregar();

    private void Recarregar()
    {
        var query = App.Db.Comunicacoes.Include(c => c.Escola).AsQueryable();
        if (ChkApenasNaoIntegrados.IsChecked == true)
            query = query.Where(c => !c.Integrado);

        _todas = query.OrderBy(c => c.Escola!.Nome).ToList();
        AtualizarResumo();
        AtualizarPainelModerno();
        AplicarFiltro();
    }

    private static readonly System.Globalization.CultureInfo Pt = new("pt-PT");

    /// <summary>v16.23: cartões de resumo no topo do módulo.</summary>
    private void AtualizarResumo()
    {
        // Sempre sobre TODAS as ligações, independentemente da opção "apenas não integrados".
        var todas = App.Db.Comunicacoes.AsNoTracking().ToList();
        TxtKpiTotal.Text = todas.Count.ToString(Pt);
        var integradas = todas.Count(c => c.Integrado);
        TxtKpiIntegradas.Text = todas.Count == 0 ? "0" : $"{integradas} ({integradas * 100.0 / todas.Count:0}%)";
        TxtKpiNaoIntegradas.Text = (todas.Count - integradas).ToString(Pt);
        TxtKpiFibra.Text = todas.Count(c => (c.TipoLigacao ?? "").Contains("Fibra", StringComparison.OrdinalIgnoreCase)).ToString(Pt);
        TxtKpiOperadoras.Text = todas.Select(c => c.Operadora?.Trim()).Where(o => !string.IsNullOrEmpty(o))
            .Distinct(StringComparer.OrdinalIgnoreCase).Count().ToString(Pt);
    }

    private void AplicarFiltro()
    {
        if (TxtPesquisa == null) return;

        IEnumerable<Comunicacao> resultado = _todas;

        var termo = TxtPesquisa?.Text?.Trim();
        if (!string.IsNullOrWhiteSpace(termo))
        {
            resultado = resultado.Where(c =>
                (c.Escola != null && c.Escola.Nome.Contains(termo, StringComparison.OrdinalIgnoreCase)) ||
                (c.Operadora != null && c.Operadora.Contains(termo, StringComparison.OrdinalIgnoreCase)) ||
                c.TipoLigacao.Contains(termo, StringComparison.OrdinalIgnoreCase));
        }

        Grid.ItemsSource = _visiveis = resultado.ToList();
    }

    private void Inserir_Click(object sender, RoutedEventArgs e)
    {
        var janela = new ComunicacaoEditWindow(null) { Owner = this };
        janela.ShowDialog();
        if (janela.Sucesso) Recarregar();
    }

    private void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (Grid.SelectedItem is not Comunicacao comunicacao) return;

        var janela = new ComunicacaoEditWindow(comunicacao) { Owner = this };
        janela.ShowDialog();
        if (janela.Sucesso) Recarregar();
    }

    private void Relatorio_Click(object sender, RoutedEventArgs e)
    {
        // (1.1) O relatório do módulo reflete exatamente o que está a ser visto na grelha ("Apenas
        // não integrados" + pesquisa), em vez de todas as comunicações.
        if (_visiveis.Count == 0)
        {
            MessageBox.Show("Não existem comunicações a corresponder ao filtro atual para incluir no relatório.",
                "Sem dados para o relatório", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "Guardar relatório de comunicações",
            Filter = "Ficheiro PDF (*.pdf)|*.pdf",
            FileName = $"Lista_Comunicacoes_{DateTime.Today:yyyyMMdd}.pdf"
        };
        if (dialog.ShowDialog() != true) return;

        try
        {
            var servico = new LeiriaDISIA.Services.RelatorioService(App.Db);
            servico.GerarListaComunicacoes(dialog.FileName, _visiveis.Select(c => c.Id).ToList());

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
            var todas = App.Db.Comunicacoes.AsNoTracking().ToList();
            BarrasComOperadora.Definir(todas.GroupBy(c => string.IsNullOrWhiteSpace(c.Operadora) ? "Sem operadora" : c.Operadora!.Trim())
                .Select(g => (g.Key, (double)g.Count(), "indigo")).OrderByDescending(g => g.Item2).Take(8));
            BarrasComTipo.Definir(todas.GroupBy(c => string.IsNullOrWhiteSpace(c.TipoLigacao) ? "Outro" : c.TipoLigacao)
                .Select(g => (g.Key, (double)g.Count(), "turquesa")).OrderByDescending(g => g.Item2));
        }
        catch (Exception ex)
        {
            // Os indicadores laterais são informativos: uma falha não pode impedir o módulo de abrir.
            System.Diagnostics.Debug.WriteLine($"Painel lateral: {ex.Message}");
        }
    }
}
