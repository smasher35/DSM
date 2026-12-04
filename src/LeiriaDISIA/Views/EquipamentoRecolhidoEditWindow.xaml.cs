using System.Windows;
using System.Windows.Controls;
using LeiriaDISIA.Models;
using Microsoft.EntityFrameworkCore;
using LeiriaDISIA.Services;

namespace LeiriaDISIA.Views;

public partial class EquipamentoRecolhidoEditWindow : Window
{
    private readonly EquipamentoRecolhido? _existente;
    private Equipamento? _equipamentoSelecionado;
    private readonly List<Escola> _todasAsEscolas;

    public bool Sucesso { get; private set; }

    /// <param name="recolha">Registo a editar; ou null para registar uma nova recolha.</param>
    public EquipamentoRecolhidoEditWindow(EquipamentoRecolhido? recolha)
    {
        InitializeComponent();

        // Perfil Guest (Services/SessaoAtual.PodeEditar): não pode criar/editar/eliminar
        // registos - fecha-se logo a seguir a abrir, com um aviso, em vez de deixar o
        // formulário aberto só para descobrir mais tarde que não consegue gravar nada.
        if (LeiriaDISIA.Services.PermissoesService.BloquearAberturaSeGuest(this)) return;

        _existente = recolha;

        // v16.31: painel lateral como no mockup — escola (cartão com "Trocar"), lista do
        // equipamento dessa escola (o já recolhido ou abatido aparece, mas não se pode escolher)
        // e o estado em pastilhas.
        _todasAsEscolas = App.Db.Escolas.Include(e => e.Agrupamento)
            .Where(e => e.Estado != EstadosEscola.Desativada).OrderBy(e => e.Nome).ToList();
        SelEscola.ItemsSource = _todasAsEscolas;
        SelEscola.SelectionChanged += (_, _) => AoMudarEscola();

        var estados = App.Db.ValoresFixos
            .Where(v => v.Grupo == GruposValorFixo.EstadoRecolha && v.Ativo)
            .Select(v => new { v.Valor, v.Ordem })
            .ToList()
            .OrderBy(v => v.Ordem)
            .ThenBy(v => OrdemEstado(v.Valor))
            .ThenBy(v => v.Valor)
            .Select(v => v.Valor)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        CmbEstado.ItemsSource = estados;
        CmbEstado.SelectionChanged += (_, _) => AtualizarEntrega();

        if (recolha == null)
        {
            _dataRecolha = DateTime.Today;
            Gaveta.Titulo = "Registar Recolha";
            Gaveta.Subtitulo = $"Equipamento levado da escola para a DISIA  ·  data automática {_dataRecolha:dd-MM-yyyy}";
            Gaveta.Dica = "Ao registar, é aberta automaticamente uma atividade DISIA pendente para a reparação.";
            CmbEstado.SelectedItem = estados.FirstOrDefault(e => e == EstadosRecolha.Pendente) ?? estados.FirstOrDefault();
            AtualizarEntrega();
            AtualizarPassos();
            return;
        }

        var completo = App.Db.EquipamentosRecolhidos.Include(r => r.Equipamento).ThenInclude(eq => eq!.Escola)
            .First(r => r.Id == recolha.Id);

        _equipamentoSelecionado = completo.Equipamento;
        _dataRecolha = completo.DataRecolha;
        Gaveta.Titulo = "Editar Recolha";
        Gaveta.Subtitulo = $"Recolhido a {completo.DataRecolha:dd-MM-yyyy}";
        Gaveta.Dica = "Os estados Entregue e Abatido encerram a recolha (com a data de entrega).";
        TxtBotaoGuardar.Text = "Guardar";

        // Numa recolha já registada não se troca a escola nem o equipamento.
        _aCarregar = true;
        SelEscola.SelectedItem = _todasAsEscolas.FirstOrDefault(e => e.Id == _equipamentoSelecionado?.EscolaId)
                                 ?? (_equipamentoSelecionado?.Escola is { } esc ? new Escola { Id = esc.Id, Nome = esc.Nome } : null);
        _aCarregar = false;
        SelEscola.PodeTrocar = false;
        TxtFiltroEquipamento.Visibility = Visibility.Collapsed;
        if (_equipamentoSelecionado != null)
        {
            _linhas = new List<LinhaEquipamentoGaveta> { new() { Equipamento = _equipamentoSelecionado, Nota = "em recolha" } };
            ListaEquipamento.ItemsSource = _linhas;
            ListaEquipamento.SelectedIndex = 0;
            TxtSemEquipamento.Visibility = Visibility.Collapsed;
        }
        AtualizarResumoEscola();

        CmbEstado.SelectedItem = estados.FirstOrDefault(e => e.Equals(completo.Estado, StringComparison.OrdinalIgnoreCase)) ?? completo.Estado;
        DpEntrega.SelectedDate = completo.DataEntrega;
        TxtObservacoes.Text = completo.Observacoes;
        AtualizarEntrega();
        AtualizarPassos();
    }

    private DateTime _dataRecolha = DateTime.Today;
    private bool _aCarregar;
    private List<LinhaEquipamentoGaveta> _linhas = new();

    private static int OrdemEstado(string estado) => Array.FindIndex(
        new[] { "Pendente", "Em Análise", "Em Reparação", "Em Espera", "Aguarda Entrega", "Entregue", "Abatido" },
        e => e.Equals(estado, StringComparison.OrdinalIgnoreCase)) is var i and >= 0 ? i : 99;

    private void AoMudarEscola()
    {
        if (_aCarregar) return;
        // Mudar de escola invalida a escolha anterior de equipamento (era de outra escola).
        _equipamentoSelecionado = null;
        TxtFiltroEquipamento.Text = "";
        CarregarEquipamentoDaEscola();
        AtualizarResumoEscola();
        AtualizarPassos();
    }

    /// <summary>Todo o equipamento da escola: o disponível primeiro; o que já tem uma recolha em
    /// curso ou está abatido aparece no fim, esbatido e sem se poder escolher (evita recolher o
    /// mesmo equipamento duas vezes).</summary>
    private void CarregarEquipamentoDaEscola()
    {
        _linhas = new();
        if (SelEscola.SelectedItem is Escola escola)
        {
            var emRecolha = App.Db.EquipamentosRecolhidos
                .Where(r => r.Estado != EstadosRecolha.Entregue && r.Estado != EstadosRecolha.Abatido)
                .Select(r => r.EquipamentoId).ToHashSet();
            _linhas = App.Db.Equipamentos.Include(eq => eq.Escola).Where(eq => eq.EscolaId == escola.Id).ToList()
                .Select(eq => eq.Estado == EstadosEquipamento.Abatido
                    ? new LinhaEquipamentoGaveta { Equipamento = eq, Disponivel = false, Nota = "abatido" }
                    : emRecolha.Contains(eq.Id)
                        ? new LinhaEquipamentoGaveta { Equipamento = eq, Disponivel = false, Nota = "já recolhido" }
                        : new LinhaEquipamentoGaveta { Equipamento = eq })
                .OrderByDescending(l => l.Disponivel).ThenBy(l => l.Equipamento.Tipo).ThenBy(l => l.Titulo)
                .ToList();
        }
        AplicarFiltroEquipamento();
    }

    private void AplicarFiltroEquipamento()
    {
        var termo = TxtFiltroEquipamento.Text.Trim();
        var visiveis = _linhas.Where(l => l.Corresponde(termo)).ToList();
        ListaEquipamento.ItemsSource = visiveis;
        var sel = visiveis.FirstOrDefault(l => l.Equipamento.Id == _equipamentoSelecionado?.Id);
        if (sel != null) ListaEquipamento.SelectedItem = sel;

        TxtSemEquipamento.Text = SelEscola.SelectedItem == null
            ? "Escolha primeiro a escola de onde o equipamento vai ser recolhido."
            : _linhas.Count == 0
                ? "Esta escola não tem equipamento registado no inventário."
                : !_linhas.Any(l => l.Disponivel)
                    ? "Esta escola não tem, atualmente, equipamento disponível para recolha (já está tudo recolhido ou abatido)."
                    : "Nenhum equipamento corresponde ao filtro.";
        TxtSemEquipamento.Visibility = visiveis.Count == 0 || !_linhas.Any(l => l.Disponivel) ? Visibility.Visible : Visibility.Collapsed;
    }

    private void AtualizarResumoEscola()
    {
        if (SelEscola.SelectedItem is not Escola escola) return;
        var pendentes = App.Db.EquipamentosRecolhidos.Count(r => r.Equipamento != null && r.Equipamento.EscolaId == escola.Id
            && r.Estado != EstadosRecolha.Entregue && r.Estado != EstadosRecolha.Abatido);
        var disponiveis = _linhas.Count(l => l.Disponivel);
        var partes = new List<string>
        {
            pendentes switch { 0 => "Sem recolhas por entregar nesta escola", 1 => "1 recolha a aguardar entrega nesta escola", _ => $"{pendentes} recolhas a aguardar entrega nesta escola" }
        };
        if (_existente == null) partes.Add(disponiveis == 1 ? "1 equipamento disponível" : $"{disponiveis} equipamentos disponíveis");
        SelEscola.Resumo = string.Join("  ·  ", partes);
    }

    private void TxtFiltroEquipamento_TextChanged(object sender, TextChangedEventArgs e) => AplicarFiltroEquipamento();

    private void ListaEquipamento_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ListaEquipamento.SelectedItem is LinhaEquipamentoGaveta { Disponivel: true } linha)
            _equipamentoSelecionado = linha.Equipamento;
        AtualizarPassos();
    }

    private void AtualizarEntrega()
    {
        var estado = CmbEstado.SelectedItem as string ?? "";
        var encerra = estado.Equals(EstadosRecolha.Entregue, StringComparison.OrdinalIgnoreCase)
                      || estado.Equals(EstadosRecolha.Abatido, StringComparison.OrdinalIgnoreCase);
        if (encerra && DpEntrega.SelectedDate == null) DpEntrega.SelectedDate = DateTime.Today;
        PainelEntrega.Visibility = encerra || DpEntrega.SelectedDate != null ? Visibility.Visible : Visibility.Collapsed;
    }

    private void AtualizarPassos() =>
        Gaveta.PassoAtual = SelEscola.SelectedItem == null ? 1 : _equipamentoSelecionado == null ? 2 : 3;

    private void Cancelar_Click(object sender, RoutedEventArgs e)
    {
        Sucesso = false;
        Close();
    }

    private void Guardar_Click(object sender, RoutedEventArgs e)
    {
        if (_equipamentoSelecionado == null)
        {
            MessageBox.Show("Escolha, na lista, o equipamento a recolher (só é possível recolher equipamento que já exista no inventário).",
                "Dados incompletos", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (CmbEstado.SelectedItem is not string estado)
        {
            MessageBox.Show("Selecione o estado da recolha.", "Dados incompletos",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var novaRecolha = _existente == null;

        EquipamentoRecolhido registo;
        if (novaRecolha)
        {
            registo = new EquipamentoRecolhido { EquipamentoId = _equipamentoSelecionado.Id };
            App.Db.EquipamentosRecolhidos.Add(registo);
        }
        else
        {
            registo = App.Db.EquipamentosRecolhidos.First(r => r.Id == _existente.Id);
        }

        var dataRecolha = _dataRecolha;
        registo.DataRecolha = dataRecolha;
        registo.Estado = estado;
        // "Entregue" e "Abatido" encerram a recolha — ambos precisam de uma data (de entrega ou
        // de abate) para deixarem de aparecer como pendentes.
        registo.DataEntrega = estado.Equals(EstadosRecolha.Entregue, StringComparison.OrdinalIgnoreCase)
                              || estado.Equals(EstadosRecolha.Abatido, StringComparison.OrdinalIgnoreCase)
            ? (DpEntrega.SelectedDate ?? DateTime.Today)
            : DpEntrega.SelectedDate;
        registo.Observacoes = string.IsNullOrWhiteSpace(TxtObservacoes.Text) ? null : TxtObservacoes.Text.Trim();

        // Quando a recolha é criada avulsa (não a partir de uma Intervenção existente), é
        // automaticamente aberta uma Atividade DISIA ("Pendente") para que a reparação fique
        // refletida no módulo de Atividades DISIA, sem passos manuais adicionais. O equipamento
        // passa para "Recolhido" assim que é recolhido, tenha ou não escola associada. Só quando
        // alguém mudar manualmente o estado desta Atividade DISIA para "Em Progresso" é que o
        // equipamento avança para "Em Reparação" (ver AtividadeDisiaEditWindow.Guardar_Click).
        if (novaRecolha)
            _equipamentoSelecionado.Estado = EstadosEquipamento.Recolhido;

        if (novaRecolha && registo.AtividadeDisiaId == null)
        {
            var descricaoEquip = $"{_equipamentoSelecionado.Tipo} {_equipamentoSelecionado.Marca} {_equipamentoSelecionado.Modelo}".Trim();
            var descricaoAtividade = $"Reparação de equipamento recolhido: {descricaoEquip} (Nº Série {_equipamentoSelecionado.NumeroSerie}).";
            if (!string.IsNullOrWhiteSpace(registo.Observacoes))
                descricaoAtividade += $" Observações: {registo.Observacoes}";

            var atividadeAuto = new AtividadeDisia
            {
                Data = dataRecolha,
                Mes = dataRecolha.Month,
                Ano = dataRecolha.Year,
                Local = _equipamentoSelecionado.Escola?.Nome,
                Descricao = descricaoAtividade,
                Estado = EstadoIntervencao.Pendente
            };
            App.Db.AtividadesDisia.Add(atividadeAuto);
            App.Db.SaveChanges();

            registo.AtividadeDisiaId = atividadeAuto.Id;
        }

        App.Db.SaveChanges();
        Sucesso = true;
        Close();
    }
}
