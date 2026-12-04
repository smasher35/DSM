using System.Windows;
using System.Windows.Controls;
using LeiriaDISIA.Models;
using Microsoft.EntityFrameworkCore;
using LeiriaDISIA.Services;

namespace LeiriaDISIA.Views;

public partial class IntervencaoQuickWindow : Window
{
    private readonly PedidoIntervencao? _pedidoOrigem;
    private readonly Escola _escola;
    private readonly List<CheckBox> _checkBoxesCategorias = new();

    public bool Sucesso { get; private set; }

    public IntervencaoQuickWindow(Escola escola, PedidoIntervencao? pedidoOrigem = null)
    {
        InitializeComponent();

        _escola = escola;
        _pedidoOrigem = pedidoOrigem;

        var detalhes = new[] { escola.Nome, escola.Agrupamento?.Nome, escola.CodGEPE == null ? null : $"Cód. GEPE {escola.CodGEPE}" };
        Gaveta.Subtitulo = string.Join("  ·  ", detalhes.Where(t => !string.IsNullOrWhiteSpace(t)));
        Gaveta.Dica = pedidoOrigem != null
            ? "Ao guardar, o pedido fica concluído e ligado a esta intervenção."
            : "A intervenção fica registada nesta escola.";
        DpData.SelectedDate = DateTime.Today;

        if (pedidoOrigem != null)
            TxtDescricao.Text = pedidoOrigem.Razao;

        // v16.31: categorias em pastilhas (CheckBox com o estilo PastilhaCheck).
        var categorias = App.Db.CategoriasIntervencao.Where(c => c.Ativa).OrderBy(c => c.Nome).ToList();
        foreach (var cat in categorias)
        {
            var cb = new CheckBox { Content = cat.Nome, Tag = cat };
            cb.SetResourceReference(StyleProperty, "PastilhaCheck");
            cb.Checked += (_, _) => AtualizarPassos();
            cb.Unchecked += (_, _) => AtualizarPassos();
            _checkBoxesCategorias.Add(cb);
            ListaCategorias.Children.Add(cb);
        }

        CmbEstado.ItemsSource = Enum.GetValues<EstadoIntervencao>();
        CmbEstado.SelectedItem = EstadoIntervencao.Fechada;
        CmbEstado.SelectionChanged += (_, _) => AtualizarMotivo();
        AtualizarMotivo();
        AtualizarPassos();
    }

    private void TxtDescricao_TextChanged(object sender, TextChangedEventArgs e) => AtualizarPassos();

    private void AtualizarMotivo()
    {
        if (PainelMotivo == null) return;
        PainelMotivo.Visibility = CmbEstado.SelectedItem is EstadoIntervencao.Pendente ? Visibility.Visible : Visibility.Collapsed;
    }

    private void AtualizarPassos()
    {
        if (Gaveta == null) return;
        Gaveta.PassoAtual = string.IsNullOrWhiteSpace(TxtDescricao.Text) ? 1
            : !_checkBoxesCategorias.Any(c => c.IsChecked == true) ? 2 : 3;
    }

    private void Cancelar_Click(object sender, RoutedEventArgs e)
    {
        Sucesso = false;
        Close();
    }

    private void Guardar_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(TxtDescricao.Text))
        {
            MessageBox.Show("Descreva o tipo de intervenção realizada.", "Dados incompletos",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var data = DpData.SelectedDate ?? DateTime.Today;
        var estado = (EstadoIntervencao)(CmbEstado.SelectedItem ?? EstadoIntervencao.Fechada);

        var intervencao = new Intervencao
        {
            Data = data,
            Mes = data.Month,
            Ano = data.Year,
            EscolaId = _escola.Id,
            AgrupamentoId = _escola.AgrupamentoId,
            Descricao = TxtDescricao.Text.Trim(),
            MaterialRecolhidoAbatido = string.IsNullOrWhiteSpace(TxtMaterial.Text) ? null : TxtMaterial.Text,
            Estado = estado,
            MotivoPendente = estado == EstadoIntervencao.Pendente ? TxtMotivoPendente.Text : null
        };

        foreach (var cb in _checkBoxesCategorias)
        {
            if (cb.IsChecked == true && cb.Tag is CategoriaIntervencao cat)
            {
                intervencao.Categorias.Add(new IntervencaoCategoria
                {
                    CategoriaIntervencaoId = cat.Id,
                    Quantidade = 1
                });
            }
        }

        App.Db.Intervencoes.Add(intervencao);
        App.Db.SaveChanges();

        if (_pedidoOrigem != null)
        {
            var pedido = App.Db.PedidosIntervencao.First(p => p.Id == _pedidoOrigem.Id);
            pedido.IntervencaoId = intervencao.Id;
            pedido.Estado = EstadoPedido.Concluido;
            pedido.DataConclusao = DateTime.Today;
            App.Db.SaveChanges();
        }

        Sucesso = true;
        Close();
    }
}
