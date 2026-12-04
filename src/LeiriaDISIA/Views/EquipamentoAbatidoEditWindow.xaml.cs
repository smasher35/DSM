using System.Windows;
using System.Windows.Controls;
using LeiriaDISIA.Models;
using Microsoft.EntityFrameworkCore;
using LeiriaDISIA.Services;

namespace LeiriaDISIA.Views;

public partial class EquipamentoAbatidoEditWindow : Window
{
    private readonly EquipamentoAbatido? _existente;
    private static readonly string[] StatusComuns = { "Abatido", "Cancelado", "Doado", "Em processo de abate", "Reciclado" };

    private Equipamento? _equipamentoSelecionado;

    public bool Sucesso { get; private set; }

    public EquipamentoAbatidoEditWindow(EquipamentoAbatido? abate)
    {
        InitializeComponent();

        // Perfil Guest (Services/SessaoAtual.PodeEditar): não pode criar/editar/eliminar
        // registos - fecha-se logo a seguir a abrir, com um aviso, em vez de deixar o
        // formulário aberto só para descobrir mais tarde que não consegue gravar nada.
        if (LeiriaDISIA.Services.PermissoesService.BloquearAberturaSeGuest(this)) return;

        _existente = abate;

        var statusConfigurados = App.Db.ValoresFixos
            .Where(v => v.Grupo == GruposValorFixo.StatusAbate && v.Ativo)
            .OrderBy(v => v.Ordem).ThenBy(v => v.Valor)
            .Select(v => v.Valor)
            .ToArray();
        CmbStatus.ItemsSource = statusConfigurados.Length > 0 ? statusConfigurados : StatusComuns;

        // v16.31: escola primeiro (opcional); a lista do passo 2 mostra o equipamento dessa escola
        // e "Procurar no inventário…" abre a pesquisa em todo o inventário.
        _escolas = App.Db.Escolas.Include(e => e.Agrupamento).OrderBy(e => e.Nome).ToList();
        SelEscola.ItemsSource = _escolas;
        SelEscola.SelectionChanged += (_, _) => AoMudarEscola();

        if (abate == null)
        {
            DpAbate.SelectedDate = DateTime.Today;
            CmbStatus.Text = "Abatido";
            AtualizarPassos();
            return;
        }

        Gaveta.Titulo = "Editar Registo de Abate";
        TxtBotaoGuardar.Text = "Guardar";

        var completo = App.Db.EquipamentosAbatidos.Include(a => a.Equipamento).ThenInclude(eq => eq!.Escola)
            .First(a => a.Id == abate.Id);

        _equipamentoSelecionado = completo.Equipamento;
        AtualizarTextoEquipamento();
        _aCarregar = true;
        SelEscola.SelectedItem = _escolas.FirstOrDefault(e => e.Id == _equipamentoSelecionado?.EscolaId);
        _aCarregar = false;
        CarregarEquipamentoDaEscola();
        TxtEscolaOuLocal.Text = abate.EscolaOuLocal;
        TxtDescricao.Text = abate.DescricaoEquipamento;
        TxtNumeroSerie.Text = abate.NumeroSerie;
        TxtNumeroInventario.Text = abate.NumeroInventario;
        DpAbate.SelectedDate = abate.DataAbate;
        CmbStatus.Text = abate.Status;
        TxtObservacoes.Text = abate.Observacoes;
        AtualizarPassos();
    }

    private List<Escola> _escolas = new();
    private bool _aCarregar;
    private List<LinhaEquipamentoGaveta> _linhas = new();

    private void AoMudarEscola()
    {
        if (_aCarregar) return;
        TxtFiltroEquipamento.Text = "";
        CarregarEquipamentoDaEscola();
        AtualizarPassos();
    }

    private void CarregarEquipamentoDaEscola()
    {
        _linhas = new();
        if (SelEscola.SelectedItem is Escola escola)
        {
            _linhas = App.Db.Equipamentos.Include(eq => eq.Escola).Where(eq => eq.EscolaId == escola.Id).ToList()
                .Select(eq => eq.Estado == EstadosEquipamento.Abatido && eq.Id != _equipamentoSelecionado?.Id
                    ? new LinhaEquipamentoGaveta { Equipamento = eq, Disponivel = false, Nota = "já abatido" }
                    : new LinhaEquipamentoGaveta { Equipamento = eq, Nota = eq.Estado == EstadosEquipamento.EmServico ? "" : (eq.Estado ?? "").ToLowerInvariant() })
                .OrderByDescending(l => l.Disponivel).ThenBy(l => l.Equipamento.Tipo).ThenBy(l => l.Titulo)
                .ToList();
            var pendentes = App.Db.EquipamentosRecolhidos.Count(r => r.Equipamento != null && r.Equipamento.EscolaId == escola.Id
                && r.Estado != EstadosRecolha.Entregue && r.Estado != EstadosRecolha.Abatido);
            SelEscola.Resumo = $"{_linhas.Count(l => l.Disponivel)} equipamentos em inventário"
                               + (pendentes > 0 ? $"  ·  {pendentes} recolhido(s) na DISIA" : "");
        }
        AplicarFiltroEquipamento();
    }

    private void AplicarFiltroEquipamento()
    {
        var termo = TxtFiltroEquipamento.Text.Trim();
        var visiveis = _linhas.Where(l => l.Corresponde(termo)).ToList();
        _aCarregar = true;
        ListaEquipamento.ItemsSource = visiveis;
        ListaEquipamento.SelectedItem = visiveis.FirstOrDefault(l => l.Equipamento.Id == _equipamentoSelecionado?.Id);
        _aCarregar = false;
        TxtSemEquipamento.Text = SelEscola.SelectedItem == null
            ? "Escolha a escola para ver o seu equipamento, ou procure no inventário."
            : _linhas.Count == 0 ? "Esta escola não tem equipamento registado no inventário." : "Nenhum equipamento corresponde ao filtro.";
        TxtSemEquipamento.Visibility = visiveis.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        ListaEquipamento.Visibility = visiveis.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void TxtFiltroEquipamento_TextChanged(object sender, TextChangedEventArgs e) => AplicarFiltroEquipamento();

    private void ListaEquipamento_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_aCarregar || ListaEquipamento.SelectedItem is not LinhaEquipamentoGaveta { Disponivel: true } linha) return;
        if (linha.Equipamento.Id == _equipamentoSelecionado?.Id) return;
        PreencherAPartirDoEquipamento(linha.Equipamento);
    }

    private void Campo_Changed(object sender, TextChangedEventArgs e) => AtualizarPassos();

    private void AtualizarPassos()
    {
        if (Gaveta == null || TxtDescricao == null || TxtNumeroSerie == null || TxtNumeroInventario == null || SelEscola == null) return;
        var temEquipamento = !string.IsNullOrWhiteSpace(TxtDescricao.Text)
                             && (!string.IsNullOrWhiteSpace(TxtNumeroSerie.Text) || !string.IsNullOrWhiteSpace(TxtNumeroInventario.Text));
        Gaveta.PassoAtual = temEquipamento ? 3 : SelEscola.SelectedItem != null || _equipamentoSelecionado != null ? 2 : 1;
    }

    /// <summary>Abre "Registar Abate" já com o equipamento indicado escolhido e os campos
    /// preenchidos — usado pelo botão "Abater" de cada equipamento em Atividades DISIA (ver
    /// Views/AtividadeDisiaEditWindow.AbaterEquipamento_Click), para abater equipamento recolhido
    /// que afinal não tem reparação sem ter de o procurar outra vez.</summary>
    /// <param name="observacoesIniciais">Texto inicial opcional para as Observações.</param>
    public EquipamentoAbatidoEditWindow(Equipamento equipamentoPreSelecionado, string? observacoesIniciais = null)
        : this((EquipamentoAbatido?)null)
    {
        if (equipamentoPreSelecionado == null) return;

        PreencherAPartirDoEquipamento(App.Db.Equipamentos.Include(eq => eq.Escola)
            .First(eq => eq.Id == equipamentoPreSelecionado.Id));

        if (!string.IsNullOrWhiteSpace(observacoesIniciais))
            TxtObservacoes.Text = observacoesIniciais;
    }

    /// <summary>
    /// Quando o equipamento não foi escolhido com "Escolher...", procura no inventário um
    /// equipamento (ainda não abatido) com o Nº de Série indicado — ou, sem Nº de Série, com o
    /// Nº de Inventário — e pergunta se o abate deve ficar associado a ele.
    /// </summary>
    /// <returns><c>false</c> para cancelar a gravação (o utilizador quer rever ou escolher o
    /// equipamento à mão); <c>true</c> para continuar, associado ou não.</returns>
    private bool AssociarEquipamentoEscritoAMao()
    {
        var serie = TxtNumeroSerie.Text?.Trim() ?? "";
        var inventario = TxtNumeroInventario.Text?.Trim() ?? "";

        var candidatos = new List<Equipamento>();
        if (serie.Length > 0)
        {
            var serieMinusc = serie.ToLower();
            candidatos = App.Db.Equipamentos.Include(eq => eq.Escola)
                .Where(eq => eq.Estado != EstadosEquipamento.Abatido
                             && eq.NumeroSerie != null && eq.NumeroSerie.Trim().ToLower() == serieMinusc)
                .ToList();
        }
        if (candidatos.Count == 0 && inventario.Length > 0)
        {
            candidatos = App.Db.Equipamentos.Include(eq => eq.Escola)
                .Where(eq => eq.Estado != EstadosEquipamento.Abatido
                             && eq.NumeroInventario != null && eq.NumeroInventario.Trim() == inventario)
                .ToList();
        }

        if (candidatos.Count == 0)
        {
            return MessageBox.Show(
                "Não foi encontrado no inventário nenhum equipamento (por abater) com este Nº de Série / Nº de Inventário.\n\n" +
                "O abate fica registado apenas como histórico, sem alterar o inventário nem as recolhas.\n\n" +
                "Gravar assim? (Escolha \"Não\" para rever os números ou usar o botão \"Escolher...\".)",
                "Equipamento não encontrado no inventário", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
        }

        if (candidatos.Count > 1)
        {
            MessageBox.Show(
                $"Há {candidatos.Count} equipamentos no inventário com este número. Use o botão \"Escolher...\" " +
                "para indicar qual deles está a ser abatido.",
                "Vários equipamentos encontrados", MessageBoxButton.OK, MessageBoxImage.Information);
            return false;
        }

        var encontrado = candidatos[0];
        var resposta = MessageBox.Show(
            "Este número corresponde a um equipamento do inventário:\n\n" +
            $"{encontrado.Tipo} {encontrado.Marca} {encontrado.Modelo}".Trim() + "\n" +
            $"Nº Série: {encontrado.NumeroSerie ?? "—"}  •  Nº Inventário: {encontrado.NumeroInventario ?? "—"}\n" +
            $"Escola: {encontrado.Escola?.Nome ?? "—"}  •  Estado atual: {encontrado.Estado}\n\n" +
            "Associar o abate a este equipamento? Passa a \"Abatido\" e deixa de aparecer em Equipamento " +
            "Recolhido, nas Intervenções e no Dashboard.\n\n" +
            "Sim — associar  •  Não — gravar só o registo do abate  •  Cancelar — voltar ao formulário",
            "Associar ao equipamento do inventário?", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);

        if (resposta == MessageBoxResult.Cancel) return false;
        if (resposta == MessageBoxResult.Yes)
        {
            _equipamentoSelecionado = encontrado;
            AtualizarTextoEquipamento();
        }
        return true;
    }

    private void AtualizarTextoEquipamento()
    {
        PainelAssociado.Visibility = _equipamentoSelecionado == null ? Visibility.Collapsed : Visibility.Visible;
        TxtEquipamentoSelecionado.Text = _equipamentoSelecionado == null
            ? ""
            : $"Ligado ao inventário: {_equipamentoSelecionado.Tipo} {_equipamentoSelecionado.Marca} {_equipamentoSelecionado.Modelo}".TrimEnd() +
              $"  ·  S/N {_equipamentoSelecionado.NumeroSerie ?? "—"}  ·  {_equipamentoSelecionado.Escola?.Nome ?? "sem escola"}";
    }

    private void EscolherEquipamento_Click(object sender, RoutedEventArgs e)
    {
        var escolaIdFiltro = SelEscola.SelectedItem?.Id;

        var picker = new EquipamentoPickerWindow(escolaIdFiltro) { Owner = this };
        if (picker.ShowDialog() != true || picker.EquipamentoSelecionado == null) return;

        PreencherAPartirDoEquipamento(App.Db.Equipamentos.Include(eq => eq.Escola)
            .First(eq => eq.Id == picker.EquipamentoSelecionado.Id));
    }

    /// <summary>Seleciona o equipamento e preenche automaticamente os campos a partir dele — usado
    /// pelo botão "Escolher..." e pelo construtor com equipamento pré-selecionado.</summary>
    private void PreencherAPartirDoEquipamento(Equipamento equipamento)
    {
        _equipamentoSelecionado = equipamento;
        AtualizarTextoEquipamento();

        // Preenche automaticamente os campos a partir do equipamento escolhido (o utilizador
        // pode sempre corrigir manualmente a seguir).
        TxtDescricao.Text = $"{_equipamentoSelecionado.Tipo} {_equipamentoSelecionado.Marca} {_equipamentoSelecionado.Modelo}".Trim();
        TxtNumeroSerie.Text = _equipamentoSelecionado.NumeroSerie;
        TxtNumeroInventario.Text = _equipamentoSelecionado.NumeroInventario;
        TxtEscolaOuLocal.Text = _equipamentoSelecionado.Escola?.Nome ?? _equipamentoSelecionado.LocalNaoEscolar;

        // Mostra a escola do equipamento e a lista dessa escola, com ele marcado.
        _aCarregar = true;
        SelEscola.SelectedItem = _escolas.FirstOrDefault(esc => esc.Id == _equipamentoSelecionado.EscolaId) ?? SelEscola.SelectedItem;
        _aCarregar = false;
        CarregarEquipamentoDaEscola();
        AtualizarPassos();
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
            MessageBox.Show("Descreva o equipamento a abater.", "Dados incompletos", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(TxtNumeroSerie.Text) && string.IsNullOrWhiteSpace(TxtNumeroInventario.Text))
        {
            MessageBox.Show("Indique o número de série ou o número de inventário do equipamento a abater.", "Dados incompletos", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (DpAbate.SelectedDate == null)
        {
            MessageBox.Show("Indique a data de abate.", "Dados incompletos", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(TxtEscolaOuLocal.Text))
        {
            MessageBox.Show("Indique a escola/local do equipamento a abater.", "Dados incompletos", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // Nº de série / inventário escrito à mão, sem usar "Escolher...": antes, o abate ficava
        // gravado SEM ligação ao inventário — o equipamento continuava "Em Serviço", a recolha
        // pendente não era encerrada e ele continuava a aparecer em Equipamento Recolhido, nas
        // Intervenções e no Dashboard. Procura-se agora o equipamento correspondente e propõe-se
        // associá-lo (também serve para corrigir abates antigos: basta abri-los e gravar).
        if (_equipamentoSelecionado == null && !AssociarEquipamentoEscritoAMao())
            return;

        var equipamentoId = _equipamentoSelecionado?.Id;

        EquipamentoAbatido abate;
        if (_existente == null)
        {
            abate = new EquipamentoAbatido();
            App.Db.EquipamentosAbatidos.Add(abate);
        }
        else
        {
            abate = App.Db.EquipamentosAbatidos.First(a => a.Id == _existente.Id);
        }

        abate.EquipamentoId = equipamentoId;
        abate.EscolaOuLocal = TxtEscolaOuLocal.Text;
        abate.DescricaoEquipamento = TxtDescricao.Text.Trim();
        abate.NumeroSerie = string.IsNullOrWhiteSpace(TxtNumeroSerie.Text) ? null : TxtNumeroSerie.Text.Trim();
        abate.NumeroInventario = string.IsNullOrWhiteSpace(TxtNumeroInventario.Text) ? null : TxtNumeroInventario.Text.Trim();
        abate.DataAbate = DpAbate.SelectedDate ?? DateTime.Today;
        abate.Status = CmbStatus.Text;
        abate.Observacoes = TxtObservacoes.Text;

        App.Db.SaveChanges();

        if (equipamentoId != null)
        {
            var equipamento = App.Db.Equipamentos.First(x => x.Id == equipamentoId);
            equipamento.Estado = EstadosEquipamento.Abatido;

            // Equipamento que estava recolhido na DISIA (ex.: sem reparação possível): encerra a
            // recolha pendente, para deixar de aparecer como "para devolver à escola".
            RecolhaEquipamentoService.FecharRecolhasPorAbate(equipamento.Id, abate.DataAbate);

            App.Db.SaveChanges();
        }

        Sucesso = true;
        Close();
    }
}
