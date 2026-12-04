using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using LeiriaDISIA.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Win32;

namespace LeiriaDISIA.Views;

public partial class ContactosWindow : Window
{
    private List<Contacto> _todos = new();

    /// <summary>Lista atualmente visível na grelha (já com a pesquisa aplicada) — usada pelo
    /// "Relatório do Módulo" para o relatório refletir exatamente o que está a ser visto.</summary>
    private List<Contacto> _visiveis = new();

    public ContactosWindow()
    {
        InitializeComponent();
        // Perfil Guest (Services/SessaoAtual.PodeEditar): acesso só de leitura a este módulo -
        // ver Services/PermissoesService.cs.
        LeiriaDISIA.Services.PermissoesService.AplicarSomenteLeituraSeGuest(BtnInserir);
        Recarregar();
    }

    private void MenuPrincipal_Click(object sender, RoutedEventArgs e) => Close();

    private void Recarregar()
    {
        _todos = App.Db.Contactos.Include(c => c.Escola).OrderBy(c => c.Nome).ToList();
        AtualizarResumo();
        AtualizarPainelModerno();
        AplicarFiltro();
    }

    private static readonly System.Globalization.CultureInfo Pt = new("pt-PT");

    /// <summary>v16.23: cartões de resumo no topo do módulo.</summary>
    private void AtualizarResumo()
    {
        TxtKpiTotal.Text = _todos.Count.ToString(Pt);
        TxtKpiEscolas.Text = _todos.Where(c => c.EscolaId != null).Select(c => c.EscolaId).Distinct().Count().ToString(Pt);
        TxtKpiTelemovel.Text = _todos.Count(c => !string.IsNullOrWhiteSpace(c.Telemovel)).ToString(Pt);
        TxtKpiEmail.Text = _todos.Count(c => !string.IsNullOrWhiteSpace(c.Email)).ToString(Pt);
    }

    private void AplicarFiltro()
    {
        var termo = TxtPesquisa?.Text?.Trim();
        _visiveis = string.IsNullOrWhiteSpace(termo)
            ? _todos
            : _todos.Where(c =>
                c.Nome.Contains(termo, StringComparison.OrdinalIgnoreCase) ||
                (c.Escola?.Nome.Contains(termo, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (c.EntidadeExterna?.Contains(termo, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (c.Funcao?.Contains(termo, StringComparison.OrdinalIgnoreCase) ?? false)
              ).ToList();
        Grid.ItemsSource = _visiveis;
    }

    private void Filtro_Changed(object sender, TextChangedEventArgs e) => AplicarFiltro();

    private void Inserir_Click(object sender, RoutedEventArgs e)
    {
        var janela = new ContactoEditWindow(null) { Owner = this };
        janela.ShowDialog();
        if (janela.Sucesso) Recarregar();
    }

    private void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (Grid.SelectedItem is not Contacto contacto) return;

        var janela = new ContactoEditWindow(contacto) { Owner = this };
        janela.ShowDialog();
        if (janela.Sucesso) Recarregar();
    }

    private void Relatorio_Click(object sender, RoutedEventArgs e)
    {
        // (1.1) O relatório do módulo reflete exatamente o que está a ser visto na grelha (pesquisa
        // aplicada), em vez de todos os contactos.
        if (_visiveis.Count == 0)
        {
            MessageBox.Show("Não existem contactos a corresponder ao filtro atual para incluir no relatório.",
                "Sem dados para o relatório", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "Guardar relatório de contactos",
            Filter = "Ficheiro PDF (*.pdf)|*.pdf",
            FileName = $"Lista_Contactos_{DateTime.Today:yyyyMMdd}.pdf"
        };
        if (dialog.ShowDialog() != true) return;

        try
        {
            var servico = new LeiriaDISIA.Services.RelatorioService(App.Db);
            servico.GerarListaContactos(dialog.FileName, _visiveis.Select(c => c.Id).ToList());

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
            BarrasContFuncao.Definir(_todos.GroupBy(c => string.IsNullOrWhiteSpace(c.Funcao) ? "Sem função" : c.Funcao!.Trim())
                .Select(g => (g.Key, (double)g.Count(), "rosa")).OrderByDescending(g => g.Item2).Take(8));
            BarrasContEscola.Definir(_todos.GroupBy(c => c.Escola?.Nome ?? c.EntidadeExterna ?? "Sem escola")
                .Select(g => (g.Key, (double)g.Count(), "azul")).OrderByDescending(g => g.Item2).Take(8));
        }
        catch (Exception ex)
        {
            // Os indicadores laterais são informativos: uma falha não pode impedir o módulo de abrir.
            System.Diagnostics.Debug.WriteLine($"Painel lateral: {ex.Message}");
        }
    }
}
