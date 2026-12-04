using System.Windows;
using System.Windows.Controls;
using LeiriaDISIA.Models;
using Microsoft.EntityFrameworkCore;
using LeiriaDISIA.Services;

namespace LeiriaDISIA.Views;

public partial class ComunicacaoEditWindow : Window
{
    private readonly Comunicacao? _existente;
    private static readonly string[] TiposLigacao = { "Fibra", "ADSL", "4G/5G", "Satélite", "Outro" };
    private static readonly string[] EstadosComunicacao = { "Ativa", "Inativa", "Pendente de Instalação", "Pendente de Integração" };

    public bool Sucesso { get; private set; }

    public ComunicacaoEditWindow(Comunicacao? comunicacao)
    {
        InitializeComponent();

        // Perfil Guest (Services/SessaoAtual.PodeEditar): não pode criar/editar/eliminar
        // registos - fecha-se logo a seguir a abrir, com um aviso, em vez de deixar o
        // formulário aberto só para descobrir mais tarde que não consegue gravar nada.
        if (LeiriaDISIA.Services.PermissoesService.BloquearAberturaSeGuest(this)) return;

        _existente = comunicacao;

        var escolas = App.Db.Escolas.Include(e => e.Agrupamento).Where(e => e.Estado != EstadosEscola.Desativada).OrderBy(e => e.Nome).ToList();
        SelEscola.ItemsSource = escolas;
        SelEscola.SelectionChanged += (_, _) => { AtualizarResumoEscola(); AtualizarPassos(); };
        CmbTipoLigacao.ItemsSource = TiposLigacao;
        CmbEstado.ItemsSource = EstadosComunicacao;

        var velocidades = App.Db.ValoresFixos
            .Where(v => v.Grupo == GruposValorFixo.VelocidadeFibra && v.Ativo)
            .OrderBy(v => v.Valor)
            .Select(v => v.Valor)
            .ToList();
        CmbVelocidadeFibra.ItemsSource = velocidades;

        CmbTipoLigacao.SelectionChanged += (_, _) => { AtualizarVisibilidadeVelocidade(); AtualizarPassos(); };
        TxtOperadora.TextChanged += (_, _) => AtualizarPassos();

        if (comunicacao == null)
        {
            CmbTipoLigacao.SelectedItem = "Fibra";
            CmbEstado.SelectedItem = "Ativa";
            DpDataInstalacao.SelectedDate = DateTime.Today;
            AtualizarVisibilidadeVelocidade();
            AtualizarPassos();
            return;
        }

        Gaveta.Titulo = "Editar Ligação de Comunicações";
        var completa = App.Db.Comunicacoes.Include(c => c.Escola).First(c => c.Id == comunicacao.Id);

        SelEscola.SelectedItem = escolas.FirstOrDefault(e => e.Id == completa.EscolaId);
        CmbTipoLigacao.Text = completa.TipoLigacao;
        CmbVelocidadeFibra.Text = completa.VelocidadeFibra;
        TxtOperadora.Text = completa.Operadora;
        TxtNumeroContrato.Text = completa.NumeroContrato;
        DpDataInstalacao.SelectedDate = completa.DataInstalacao;
        ChkIntegrado.IsChecked = completa.Integrado;
        CmbEstado.Text = completa.Estado;
        TxtObservacoes.Text = completa.Observacoes;
        AtualizarVisibilidadeVelocidade();
        AtualizarPassos();
    }

    private void AtualizarPassos()
    {
        if (Gaveta == null) return;
        Gaveta.PassoAtual = SelEscola.SelectedItem == null ? 1
            : string.IsNullOrWhiteSpace(CmbTipoLigacao.Text) || string.IsNullOrWhiteSpace(TxtOperadora.Text) ? 2 : 3;
    }

    private void AtualizarResumoEscola()
    {
        if (SelEscola.SelectedItem is not Escola escola) return;
        var outras = App.Db.Comunicacoes.Where(c => c.EscolaId == escola.Id && (_existente == null || c.Id != _existente.Id))
            .Select(c => c.TipoLigacao + (c.Operadora == null ? "" : " · " + c.Operadora)).ToList();
        SelEscola.Resumo = outras.Count == 0
            ? "Ainda sem ligações registadas nesta escola"
            : $"Já tem {outras.Count} ligação(ões): {string.Join(", ", outras.Take(3))}{(outras.Count > 3 ? "…" : "")}";
    }

    private void AtualizarVisibilidadeVelocidade()
    {
        var ehFibra = (CmbTipoLigacao.Text ?? "").Equals("Fibra", StringComparison.OrdinalIgnoreCase);
        CmbVelocidadeFibra.IsEnabled = ehFibra;
        TxtVelocidadeLabel.Opacity = ehFibra ? 1 : 0.5;
    }

    private void Cancelar_Click(object sender, RoutedEventArgs e)
    {
        Sucesso = false;
        Close();
    }

    private void Guardar_Click(object sender, RoutedEventArgs e)
    {
        if (SelEscola.SelectedItem is not Escola escola)
        {
            MessageBox.Show("Selecione a escola.", "Dados incompletos", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (DpDataInstalacao.SelectedDate == null)
        {
            MessageBox.Show("Indique a data.", "Dados incompletos", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        Comunicacao comunicacao;
        if (_existente == null)
        {
            comunicacao = new Comunicacao();
            App.Db.Comunicacoes.Add(comunicacao);
        }
        else
        {
            comunicacao = App.Db.Comunicacoes.First(c => c.Id == _existente.Id);
        }

        comunicacao.EscolaId = escola.Id;
        comunicacao.TipoLigacao = string.IsNullOrWhiteSpace(CmbTipoLigacao.Text) ? "Fibra" : CmbTipoLigacao.Text.Trim();
        comunicacao.VelocidadeFibra = string.IsNullOrWhiteSpace(CmbVelocidadeFibra.Text) ? null : CmbVelocidadeFibra.Text.Trim();
        comunicacao.Operadora = string.IsNullOrWhiteSpace(TxtOperadora.Text) ? null : TxtOperadora.Text.Trim();
        comunicacao.NumeroContrato = string.IsNullOrWhiteSpace(TxtNumeroContrato.Text) ? null : TxtNumeroContrato.Text.Trim();
        comunicacao.DataInstalacao = DpDataInstalacao.SelectedDate;
        comunicacao.Integrado = ChkIntegrado.IsChecked == true;
        comunicacao.Estado = string.IsNullOrWhiteSpace(CmbEstado.Text) ? "Ativa" : CmbEstado.Text.Trim();
        comunicacao.Observacoes = string.IsNullOrWhiteSpace(TxtObservacoes.Text) ? null : TxtObservacoes.Text.Trim();

        App.Db.SaveChanges();
        Sucesso = true;
        Close();
    }
}
