using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Button = System.Windows.Controls.Button;
using LeiriaDISIA.Models;
using LeiriaDISIA.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Win32;

namespace LeiriaDISIA.Views;

public partial class IntervencaoEditWindow : Window
{
    private class LinhaEquipamento
    {
        public int EquipamentoId { get; set; }
        public string NumeroSerie { get; set; } = "";
        public string NumeroInventario { get; set; } = "";
        public string Descricao { get; set; } = "";
        public int? PersistedId { get; set; }

        // v16.36: textos e ícone para as listas em cartão
        public string Icone => IconeEquipamento.Para(Descricao);
        public string Cor => IconeEquipamento.CorPara(Descricao);
        public string Detalhe => string.Join("  ·  ", new[]
        {
            string.IsNullOrWhiteSpace(NumeroSerie) ? null : "S/N " + NumeroSerie,
            string.IsNullOrWhiteSpace(NumeroInventario) ? null : "Inv. " + NumeroInventario
        }.Where(s => s != null));
    }

    private class LinhaRecolhidoEscola
    {
        public int Id { get; set; }
        public string TituloLinha { get; set; } = "";
        public string SubtituloLinha { get; set; } = "";
        public string Estado { get; set; } = "";
        public Brush CorFundo { get; set; } = Brushes.Gray;
        public bool PodeDevolver { get; set; }
    }

    private readonly Intervencao? _existente;

    /// <summary>Pedido de origem da intervenção — vem já preenchido quando a janela é aberta a
    /// partir de "Criar Intervenção" no <see cref="PedidoEditWindow"/>, ou pode ser preenchido
    /// depois, a meio da edição, através do botão "🔗 Associar a um Pedido..." (ver
    /// <see cref="AssociarPedido_Click"/>) — para intervenções registadas diretamente, sem passar
    /// pelo módulo de Pedidos. Em qualquer dos dois casos, ao gravar com o Estado "Fechada" este
    /// pedido é automaticamente marcado como concluído (ver o fim de <see cref="Guardar_Click"/>).</summary>
    private PedidoIntervencao? _pedidoOrigem;

    /// <summary>Cópia do valor de <see cref="_pedidoOrigem"/> tal como estava quando a janela
    /// abriu (antes de qualquer clique em "Associar"/"Remover associação"). Serve só para
    /// <see cref="Guardar_Click"/> conseguir distinguir "nunca houve pedido associado" de
    /// "havia um pedido associado e o utilizador removeu-o agora" — neste segundo caso é preciso
    /// desfazer o vínculo também na base de dados (ver Guardar_Click), não só em memória.</summary>
    private PedidoIntervencao? _pedidoOrigemInicial;
    private readonly List<CheckBox> _checkBoxesCategorias = new();
    private readonly List<Escola> _todasAsEscolas;
    private int? _intervencaoIdGuardada;

    private readonly ObservableCollection<LinhaEquipamento> _intervencionados = new();
    private readonly ObservableCollection<LinhaEquipamento> _recolhidos = new();
    private readonly ObservableCollection<LinhaEquipamento> _abatidos = new();
    private readonly ObservableCollection<LinhaEquipamento> _novosEntregues = new();

    /// <summary>Equipamento devolvido à escola durante esta sessão de edição (botão "Devolver à
    /// Escola" — ver DevolverRecolhido_Click), ainda por confirmar. A alteração ao Estado/
    /// DataEntrega do registo (e ao Estado do respetivo Equipamento) fica só em memória, nas
    /// entidades já rastreadas por App.Db — NÃO se chama SaveChanges nesse clique — até esta
    /// intervenção ser gravada com sucesso (ver Guardar()), que é o único momento em que a
    /// devolução é persistida, em conjunto com o resto da intervenção. Bug corrigido 18/09/2026:
    /// antes disto, a devolução era gravada de imediato no clique, pelo que cancelar a intervenção
    /// a seguir (Cancelar_Click, X da janela, etc.) não desfazia nada — o equipamento ficava
    /// "Entregue"/"Em Serviço" na base de dados órfão de qualquer intervenção, sem sequer aparecer
    /// depois em "Equipamento Recolhido". Se a janela fechar sem gravar, estas entidades são
    /// recarregadas a partir da base de dados (ver ReverterDevolucoesPendentes, chamado no evento
    /// Closed) para desfazer a alteração em memória — também evita que uma gravação não
    /// relacionada, feita mais tarde noutra janela, arraste esta alteração pendente para a base de
    /// dados (App.Db é um único DbContext, partilhado por toda a aplicação).</summary>
    private readonly List<EquipamentoRecolhido> _devolucoesPendentes = new();

    public bool Sucesso { get; private set; }

    public IntervencaoEditWindow(Intervencao? intervencao, Escola? escolaPreSelecionada = null,
        PedidoIntervencao? pedidoOrigem = null, bool importarPdfAoAbrir = false)
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            CarregarEquipamentoDaEscola(); // v16.35: marca o que já está na intervenção
            AtualizarKpisIntervencao();
            AtualizarMotivo();
        };

        // Ao contrário da maioria das janelas de inserção/edição (ver Views/PedidoEditWindow.xaml.cs
        // e outras, que usam SizeToContent="Height"), esta janela não pode usar esse mecanismo —
        // tem secções que dividem o espaço disponível proporcionalmente (Height="*", ver COLUNA 2 e
        // COLUNA 3 em IntervencaoEditWindow.xaml) em vez de crescerem para caber o conteúdo, e
        // SizeToContent trataria essas linhas "*" como "Auto", quebrando essa divisão. Em vez disso,
        // limita-se aqui a altura inicial (definida no XAML) à área de trabalho disponível, para
        // nunca abrir maior do que o ecrã permite — como a janela continua com
        // ResizeMode="CanResize", quem precisar de mais altura (ecrã maior) pode sempre a
        // redimensionar à mão depois.
        // v16.36: ocupa o ecrã quase todo (num 27" cabe tudo sem deslocar): largura até 1920 px,
        // altura de toda a área de trabalho.
        var area = SystemParameters.WorkArea;
        Width = Math.Max(Math.Min(MinWidth, area.Width - 20), Math.Min(area.Width - 40, 1920));
        Height = Math.Max(Math.Min(MinHeight, area.Height - 10), area.Height - 30);

        // Perfil Guest (Services/SessaoAtual.PodeEditar): não pode criar/editar/eliminar
        // registos - fecha-se logo a seguir a abrir, com um aviso, em vez de deixar o
        // formulário aberto só para descobrir mais tarde que não consegue gravar nada.
        if (LeiriaDISIA.Services.PermissoesService.BloquearAberturaSeGuest(this)) return;
        // Modo Compacto (Administração → Aparência): em ecrãs pequenos/portáteis, encolhe a
        // janela para caber na área de trabalho disponível - ver Services/JanelaTamanhoHelper.cs.
        // Sem efeito em ecrãs normais/grandes ou com o modo desativado.
        JanelaTamanhoHelper.AjustarSePreciso(this);
        // 1.2.1: tinge a barra de titulo nativa com um tom azul sobrio, consistente com a
        // identidade da aplicacao - ver Services/TitleBarService.cs. A janela continua nativa;
        // mover, minimizar, maximizar, fechar e o comportamento modal nao sao afetados.
        SourceInitialized += (_, _) => TitleBarService.AplicarCorSobria(this);

        // Garante que uma devolução feita com "Devolver à Escola" mas nunca confirmada com
        // Guardar() é desfeita, seja qual for a forma como a janela fecha (botão "Cancelar", X da
        // janela, Alt+F4, Esc) — ver o comentário completo em _devolucoesPendentes. Depois de um
        // Guardar() bem-sucedido a lista já fica vazia, pelo que esta chamada não faz nada.
        Closed += (_, _) => ReverterDevolucoesPendentes();

        _existente = intervencao;
        _pedidoOrigem = pedidoOrigem;
        _pedidoOrigemInicial = pedidoOrigem;

        _todasAsEscolas = App.Db.Escolas.Include(e => e.Agrupamento).Where(e => e.Estado != EstadosEscola.Desativada).OrderBy(e => e.Nome).ToList();
        CmbEscola.ItemsSource = _todasAsEscolas;
        CmbEstado.ItemsSource = Enum.GetValues<EstadoIntervencao>();

        GridIntervencionados.ItemsSource = _intervencionados;
        GridRecolhidos.ItemsSource = _recolhidos;
        GridAbatidos.ItemsSource = _abatidos;
        GridNovosEntregues.ItemsSource = _novosEntregues;
        foreach (var l in new[] { _intervencionados, _recolhidos, _abatidos, _novosEntregues })
            l.CollectionChanged += (_, _) => AtualizarKpisIntervencao();
        CmbEstado.SelectionChanged += (_, _) => AtualizarMotivo();

        foreach (var cat in App.Db.CategoriasIntervencao.Where(c => c.Ativa).OrderBy(c => c.Nome))
        {
            // Width fixa para caberem duas por linha no WrapPanel (ver IntervencaoEditWindow.xaml) —
            // a coluna tem 360px de largura; 165px por caixa deixa uma margem confortável para a
            // marca de verificação e o texto, mesmo em nomes de categoria mais compridos.
            // v16.36: pastilhas com a cor da categoria (a mesma da grelha do módulo).
            var conteudo = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
            conteudo.Children.Add(new System.Windows.Shapes.Ellipse
            {
                Width = 8, Height = 8, Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center,
                Fill = CoresDestaque.Pincel(string.IsNullOrWhiteSpace(cat.CorHex) ? "cinza" : cat.CorHex)
            });
            conteudo.Children.Add(new TextBlock { Text = cat.Nome, VerticalAlignment = VerticalAlignment.Center });
            var cb = new CheckBox { Content = conteudo, Tag = cat };
            cb.SetResourceReference(StyleProperty, "PastilhaCheck");
            cb.Checked += (_, _) => AtualizarKpisIntervencao();
            cb.Unchecked += (_, _) => AtualizarKpisIntervencao();
            _checkBoxesCategorias.Add(cb);
            ListaCategorias.Children.Add(cb);
        }

        if (intervencao == null)
        {
            TxtTitulo.Text = "Registar Intervenção";
            DpData.SelectedDate = DateTime.Today;
            CmbEstado.SelectedItem = EstadoIntervencao.Fechada;

            if (escolaPreSelecionada != null)
                CmbEscola.SelectedItem = _todasAsEscolas.FirstOrDefault(e => e.Id == escolaPreSelecionada.Id);

            if (pedidoOrigem != null)
            {
                TxtDescricao.Text = pedidoOrigem.Razao;
                TxtNumeroSuporteSiga.Text = pedidoOrigem.NumeroSuporteSiga;
            }

            AtualizarPainelPedidoAssociado();
            AtualizarRecolhidosDaEscola();

            // Atalho a partir do botão "📄 Importar Intervenção PDF" na barra de ferramentas do
            // módulo (ver IntervencoesWindow.ImportarPdf_Click) - poupa um clique a quem já sabe
            // que vai importar, abrindo logo o diálogo de seleção do ficheiro. Usa Dispatcher para
            // só disparar depois de a janela estar completamente desenhada (o diálogo de ficheiro
            // fica corretamente centrado sobre ela).
            if (importarPdfAoAbrir)
                Dispatcher.BeginInvoke(new Action(ExecutarImportacaoPdf), System.Windows.Threading.DispatcherPriority.Loaded);

            return;
        }

        TxtTitulo.Text = "Editar Intervenção";
        _intervencaoIdGuardada = intervencao.Id;
        BtnImprimirPdf.IsEnabled = true;

        var completa = App.Db.Intervencoes.Include(i => i.Escola).ThenInclude(e => e!.Agrupamento)
            .Include(i => i.Categorias)
            .Include(i => i.EquipamentosIntervencionados).ThenInclude(ie => ie.Equipamento)
            .First(i => i.Id == intervencao.Id);

        CmbEscola.SelectedItem = _todasAsEscolas.FirstOrDefault(e => e.Id == completa.EscolaId);
        DpData.SelectedDate = completa.Data;
        TxtDescricao.Text = completa.Descricao;
        TxtNumeroSuporteSiga.Text = completa.NumeroSuporteSiga;
        CmbEstado.SelectedItem = completa.Estado;
        TxtMotivoPendente.Text = completa.MotivoPendente;

        var idsCategorias = completa.Categorias.Select(c => c.CategoriaIntervencaoId).ToHashSet();
        foreach (var cb in _checkBoxesCategorias)
            cb.IsChecked = cb.Tag is CategoriaIntervencao cat && idsCategorias.Contains(cat.Id);

        foreach (var ie in completa.EquipamentosIntervencionados)
        {
            if (ie.Equipamento == null) continue;
            _intervencionados.Add(new LinhaEquipamento
            {
                EquipamentoId = ie.EquipamentoId,
                NumeroSerie = ie.Equipamento.NumeroSerie,
                NumeroInventario = ie.Equipamento.NumeroInventario,
                Descricao = $"{ie.Equipamento.Tipo} {ie.Equipamento.Marca} {ie.Equipamento.Modelo}".Trim(),
                PersistedId = ie.Id
            });
        }

        foreach (var r in App.Db.EquipamentosRecolhidos.Include(r => r.Equipamento)
                     .Where(r => r.IntervencaoId == intervencao.Id || r.IntervencaoDisiaId == intervencao.Id))
        {
            if (r.Equipamento == null) continue;
            _recolhidos.Add(new LinhaEquipamento
            {
                EquipamentoId = r.EquipamentoId,
                NumeroSerie = r.Equipamento.NumeroSerie,
                NumeroInventario = r.Equipamento.NumeroInventario,
                Descricao = $"{r.Equipamento.Tipo} {r.Equipamento.Marca} {r.Equipamento.Modelo}".Trim(),
                PersistedId = r.Id
            });
        }

        foreach (var a in App.Db.EquipamentosAbatidos.Include(a => a.Equipamento).Where(a => a.IntervencaoId == intervencao.Id))
        {
            if (a.Equipamento == null) continue;
            _abatidos.Add(new LinhaEquipamento
            {
                EquipamentoId = a.Equipamento.Id,
                NumeroSerie = a.Equipamento.NumeroSerie,
                NumeroInventario = a.Equipamento.NumeroInventario,
                Descricao = $"{a.Equipamento.Tipo} {a.Equipamento.Marca} {a.Equipamento.Modelo}".Trim(),
                PersistedId = a.Id
            });
        }

        foreach (var n in App.Db.IntervencaoEquipamentosNovos.Include(n => n.Equipamento).Where(n => n.IntervencaoId == intervencao.Id))
        {
            if (n.Equipamento == null) continue;
            _novosEntregues.Add(new LinhaEquipamento
            {
                EquipamentoId = n.Equipamento.Id,
                NumeroSerie = n.Equipamento.NumeroSerie,
                NumeroInventario = n.Equipamento.NumeroInventario,
                Descricao = $"{n.Equipamento.Tipo} {n.Equipamento.Marca} {n.Equipamento.Modelo}".Trim(),
                PersistedId = n.Id
            });
        }

        // Recupera o pedido já associado a esta intervenção (se algum), tal como a mesma lógica
        // usada ao gravar (ver o fim de Guardar_Click): ou via PedidoOrigemId (nasceu do pedido),
        // ou via IntervencaoId no próprio pedido (associado depois, através deste ecrã). Serve só
        // para mostrar corretamente o painel "Pedido de Intervenção" — a atribuição em si ao
        // gravar já continua a ser feita do mesmo modo que sempre foi.
        _pedidoOrigem = completa.PedidoOrigemId != null
            ? App.Db.PedidosIntervencao.Find(completa.PedidoOrigemId)
            : App.Db.PedidosIntervencao.FirstOrDefault(p => p.IntervencaoId == completa.Id);
        _pedidoOrigemInicial = _pedidoOrigem;

        AtualizarPainelPedidoAssociado();
        AtualizarRecolhidosDaEscola();
        CarregarEquipamentoDaEscola();
        AtualizarKpisIntervencao();
    }

    /// <summary>Botão "📄 Importar do PDF" — ver <see cref="ExecutarImportacaoPdf"/>.</summary>
    private void ImportarPdf_Click(object sender, RoutedEventArgs e) => ExecutarImportacaoPdf();

    /// <summary>Lê um Relatório de Intervenção em PDF gerado anteriormente pela própria aplicação
    /// (ver <see cref="Services.IntervencaoPdfImportService"/>) e pré-preenche este formulário com
    /// os dados encontrados. NUNCA grava nada na base de dados por si só — só depois de rever os
    /// dados é que o utilizador clica em "Guardar Intervenção", exatamente como em qualquer outra
    /// utilização deste formulário (criar a partir de um Pedido, ou manualmente). Campos que não
    /// forem encontrados no PDF ficam simplesmente como estavam, para preenchimento manual.</summary>
    private void ExecutarImportacaoPdf()
    {
        var dialogo = new OpenFileDialog
        {
            Title = "Selecionar Relatório de Intervenção (PDF)",
            Filter = "Ficheiros PDF (*.pdf)|*.pdf",
            CheckFileExists = true
        };
        if (dialogo.ShowDialog(this) != true) return;

        IntervencaoPdfImportService.Resultado resultado;
        Mouse.OverrideCursor = Cursors.Wait;
        try
        {
            resultado = new IntervencaoPdfImportService().Importar(dialogo.FileName);
        }
        finally
        {
            Mouse.OverrideCursor = null;
        }

        if (!resultado.Sucesso)
        {
            MessageBox.Show(resultado.MensagemErro ?? "Não foi possível importar o ficheiro selecionado.",
                "Importação falhada", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        var avisos = new List<string>();

        if (resultado.EscolaId != null)
            CmbEscola.SelectedItem = _todasAsEscolas.FirstOrDefault(esc => esc.Id == resultado.EscolaId);
        else if (!string.IsNullOrWhiteSpace(resultado.EscolaNomeLido))
            avisos.Add($"Não foi possível encontrar a escola \"{resultado.EscolaNomeLido}\" — selecione-a manualmente.");

        if (resultado.Data != null) DpData.SelectedDate = resultado.Data;
        if (resultado.Estado != null) CmbEstado.SelectedItem = resultado.Estado;
        if (!string.IsNullOrWhiteSpace(resultado.Descricao)) TxtDescricao.Text = resultado.Descricao;

        foreach (var cb in _checkBoxesCategorias)
        {
            var categoria = (CategoriaIntervencao)cb.Tag;
            if (resultado.CategoriaIds.Contains(categoria.Id)) cb.IsChecked = true;
        }

        var equipamentosImportados = 0;
        var equipamentosIgnorados = 0;
        foreach (var linha in resultado.Equipamentos)
        {
            // Uma linha só pode ser adicionada à grelha se o Nº de Série lido corresponder a um
            // equipamento realmente existente NA ESCOLA importada (o formulário só permite associar
            // equipamento da escola selecionada — ver AdicionarLinha) - caso contrário fica de fora,
            // e é contabilizada no aviso final para o utilizador a associar manualmente se for caso disso.
            var equipamento = linha.EquipamentoId != null ? App.Db.Equipamentos.Find(linha.EquipamentoId) : null;
            if (equipamento == null || (resultado.EscolaId != null && equipamento.EscolaId != resultado.EscolaId))
            {
                equipamentosIgnorados++;
                continue;
            }

            if (_intervencionados.Any(l => l.EquipamentoId == equipamento.Id)) continue; // já estava na lista

            _intervencionados.Add(new LinhaEquipamento
            {
                EquipamentoId = equipamento.Id,
                NumeroSerie = equipamento.NumeroSerie,
                NumeroInventario = equipamento.NumeroInventario,
                Descricao = $"{equipamento.Tipo} {equipamento.Marca} {equipamento.Modelo}".Trim()
            });
            equipamentosImportados++;
        }

        if (equipamentosIgnorados > 0)
            avisos.Add($"{equipamentosIgnorados} linha(s) de equipamento do relatório não puderam ser associadas " +
                       "automaticamente (número de série não encontrado na base de dados, ou equipamento de outra " +
                       "escola) — adicione-as manualmente em \"Equipamento Intervencionado\", se necessário.");

        var mensagem = "Dados importados do PDF com sucesso. Reveja os campos preenchidos antes de gravar.";
        if (equipamentosImportados > 0) mensagem += $"\n\n{equipamentosImportados} equipamento(s) associado(s) automaticamente.";
        if (avisos.Count > 0) mensagem += "\n\n" + string.Join("\n", avisos);

        MessageBox.Show(mensagem, "Importação concluída", MessageBoxButton.OK,
            avisos.Count > 0 ? MessageBoxImage.Warning : MessageBoxImage.Information);
    }

    private void TxtPesquisaEscola_TextChanged(object sender, TextChangedEventArgs e)
    {
        var termo = TxtPesquisaEscola.Text.Trim();
        var filtradas = string.IsNullOrWhiteSpace(termo)
            ? _todasAsEscolas
            : _todasAsEscolas.Where(esc =>
                esc.Nome.Contains(termo, StringComparison.OrdinalIgnoreCase) ||
                (esc.Localidade ?? "").Contains(termo, StringComparison.OrdinalIgnoreCase) ||
                (esc.CodGEPE?.ToString() ?? "").Contains(termo, StringComparison.OrdinalIgnoreCase))
              .ToList();

        var selecionadaAtual = CmbEscola.SelectedItem as Escola;
        CmbEscola.ItemsSource = filtradas;
        if (selecionadaAtual != null && filtradas.Contains(selecionadaAtual))
            CmbEscola.SelectedItem = selecionadaAtual;
    }

    private void CmbEscola_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CmbEscola.SelectedItem is Escola escola)
        {
            // v16.36: cartão da escola escolhida + subtítulo do cabeçalho
            TxtEscolaNome.Text = escola.Nome;
            TxtEscolaInfo.Text = string.Join("  ·  ", new[]
            {
                escola.Localidade, escola.Agrupamento?.Nome, escola.CodGEPE == null ? null : $"GEPE {escola.CodGEPE}"
            }.Where(t => !string.IsNullOrWhiteSpace(t)));
            TileEscola.Nome = escola.IconeTipo;
            TileEscola.Cor = escola.CorTipo;
            CartaoEscolaEscolhida.Visibility = Visibility.Visible;
            LayoutModerno.SetSubtitulo(HeroIntervencao, $"{escola.Nome}  ·  {escola.Agrupamento?.Nome}");
            try
            {
                var ano = (DpData.SelectedDate ?? DateTime.Today).Year;
                KpiIntEscolaAno.Valor = App.Db.Intervencoes.Count(i => i.EscolaId == escola.Id && i.Data.Year == ano
                    && (_existente == null || i.Id != _existente.Id)).ToString();
                KpiIntEscolaAno.Rotulo = $"outras nesta escola em {ano}";
            }
            catch { KpiIntEscolaAno.Valor = "—"; }
        }
        else
        {
            TxtEscolaInfo.Text = "";
            CartaoEscolaEscolhida.Visibility = Visibility.Collapsed;
            LayoutModerno.SetSubtitulo(HeroIntervencao, "Escolha a escola, descreva a intervenção e indique o equipamento envolvido");
            KpiIntEscolaAno.Valor = "—";
        }

        AtualizarRecolhidosDaEscola();
        // v16.42: faltava — a lista "Equipamento desta escola" não era carregada ao escolher a escola
        TxtFiltroEquipEscola.Text = "";
        CarregarEquipamentoDaEscola();
        AtualizarKpisIntervencao();
    }

    /// <summary>Atualiza o painel "Pedido de Intervenção" (mensagem informativa + visibilidade dos
    /// botões) conforme haja, ou não, um pedido associado (<see cref="_pedidoOrigem"/>) nesta
    /// intervenção — ver <see cref="AssociarPedido_Click"/> e <see cref="RemoverAssociacaoPedido_Click"/>.</summary>
    private void AtualizarPainelPedidoAssociado()
    {
        if (_pedidoOrigem == null)
        {
            TxtPedidoAssociadoInfo.Text =
                "Esta intervenção não está associada a nenhum pedido — ao fechá-la, nenhum pedido será encerrado automaticamente.";
            BtnAssociarPedido.Visibility = Visibility.Visible;
            BtnRemoverAssociacaoPedido.Visibility = Visibility.Collapsed;
        }
        else
        {
            TxtPedidoAssociadoInfo.Text =
                $"Associada ao pedido de {_pedidoOrigem.DataPedido:dd/MM/yyyy} — {_pedidoOrigem.Escola?.Nome} " +
                $"({_pedidoOrigem.Solicitante}): \"{_pedidoOrigem.Razao}\". Ao fechar esta intervenção, este pedido é " +
                "automaticamente marcado como concluído.";
            BtnAssociarPedido.Visibility = Visibility.Collapsed;
            BtnRemoverAssociacaoPedido.Visibility = Visibility.Visible;
        }
    }

    /// <summary>Permite associar esta intervenção a um pedido já existente, quando ela foi (ou
    /// está a ser) registada diretamente, sem passar pelo módulo de Pedidos — para que, ao fechá-
    /// -la, o pedido seja também automaticamente marcado como concluído, tal como já acontecia
    /// quando a intervenção nasce a partir do próprio pedido (ver <see cref="PedidoEditWindow"/>).
    /// Ao escolher um pedido, a Escola desta intervenção passa a ser a do pedido (substitui a que
    /// estivesse selecionada, para não ficar inconsistente com o pedido escolhido), e a Descrição
    /// é preenchida com a Razão do pedido, mas só se ainda estiver vazia (não substitui uma
    /// descrição que o utilizador já tenha escrito).</summary>
    private void AssociarPedido_Click(object sender, RoutedEventArgs e)
    {
        var janela = new SelecionarPedidoWindow { Owner = this };
        if (janela.ShowDialog() != true || janela.PedidoSelecionado == null) return;

        _pedidoOrigem = janela.PedidoSelecionado;

        CmbEscola.SelectedItem = _todasAsEscolas.FirstOrDefault(esc => esc.Id == _pedidoOrigem.EscolaId);
        if (string.IsNullOrWhiteSpace(TxtDescricao.Text))
            TxtDescricao.Text = _pedidoOrigem.Razao;
        if (string.IsNullOrWhiteSpace(TxtNumeroSuporteSiga.Text))
            TxtNumeroSuporteSiga.Text = _pedidoOrigem.NumeroSuporteSiga;

        AtualizarPainelPedidoAssociado();
    }

    private void RemoverAssociacaoPedido_Click(object sender, RoutedEventArgs e)
    {
        _pedidoOrigem = null;
        AtualizarPainelPedidoAssociado();
    }

    private void AtualizarRecolhidosDaEscola()
    {
        ListaRecolhidosEscola.Items.Clear();

        if (CmbEscola.SelectedItem is not Escola escola)
        {
            TxtSemRecolhidos.Visibility = Visibility.Visible;
            TxtSemRecolhidos.Text = "Selecione uma escola para ver o equipamento recolhido.";
            return;
        }

        // Ids de registos já marcados como "Devolvido" nesta sessão (ver DevolverRecolhido_Click),
        // mas ainda por gravar — a consulta abaixo vai à base de dados, que ainda não sabe da
        // devolução (só é gravada em Guardar(), ver _devolucoesPendentes), por isso exclui-se aqui
        // manualmente para a lista não continuar a mostrar equipamento que acabou de ser devolvido.
        var idsPendentesDevolucao = _devolucoesPendentes.Select(r => r.Id).ToHashSet();

        var recolhidos = App.Db.EquipamentosRecolhidos
            .Include(r => r.Equipamento)
            .Where(r => r.DataEntrega == null && r.Equipamento != null && r.Equipamento.EscolaId == escola.Id)
            .OrderBy(r => r.DataRecolha)
            .ToList()
            .Where(r => !idsPendentesDevolucao.Contains(r.Id))
            .ToList();

        foreach (var r in recolhidos)
        {
            ListaRecolhidosEscola.Items.Add(new LinhaRecolhidoEscola
            {
                Id = r.Id,
                TituloLinha = $"{r.Equipamento!.Tipo} — Nº Série {r.Equipamento.NumeroSerie}",
                SubtituloLinha = $"Recolhido em {r.DataRecolha:dd/MM/yyyy}  •  {r.DiasEmRecolha} dia(s)",
                Estado = r.Estado,
                CorFundo = (Brush)new System.Windows.Media.BrushConverter().ConvertFromString(r.CorTempo)!,
                PodeDevolver = r.PodeSerEntregue
            });
        }

        TxtSemRecolhidos.Visibility = recolhidos.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        TxtSemRecolhidos.Text = "Sem equipamento recolhido para esta escola.";
    }

    private void DevolverRecolhido_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: int id }) return;

        var registo = App.Db.EquipamentosRecolhidos.Include(r => r.Equipamento).First(r => r.Id == id);
        if (!registo.PodeSerEntregue)
        {
            MessageBox.Show("Só é possível devolver equipamento depois de a Atividade DISIA de reparação ser fechada (estado 'Aguarda Entrega').",
                "Devolução não permitida", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        registo.Estado = EstadosRecolha.Entregue;
        registo.DataEntrega = DateTime.Today;
        if (registo.Equipamento != null)
            registo.Equipamento.Estado = EstadosEquipamento.EmServico;

        // A devolução só é persistida quando esta intervenção for gravada com sucesso (ver
        // Guardar(), que liga o registo à intervenção via IntervencaoEntregaId e só aí chama
        // SaveChanges) — NÃO se chama SaveChanges aqui. Ver o comentário completo em
        // _devolucoesPendentes sobre porquê (bug corrigido 18/09/2026: gravar de imediato aqui
        // deixava a devolução por desfazer se a intervenção fosse depois cancelada).
        _devolucoesPendentes.Add(registo);
        AtualizarRecolhidosDaEscola();
    }

    /// <summary>Desfaz, em memória, as devoluções feitas com "Devolver à Escola"
    /// (DevolverRecolhido_Click) durante esta sessão de edição mas nunca confirmadas com Guardar()
    /// — recarrega cada registo e respetivo equipamento a partir da base de dados, anulando a
    /// alteração ainda não gravada. Chamado sempre que a janela fecha (evento Closed, ver
    /// construtor); depois de um Guardar() bem-sucedido a lista já está vazia, pelo que não há nada
    /// a reverter. Ver o comentário completo em _devolucoesPendentes.</summary>
    private void ReverterDevolucoesPendentes()
    {
        foreach (var registo in _devolucoesPendentes)
        {
            App.Db.Entry(registo).Reload();
            if (registo.Equipamento != null)
                App.Db.Entry(registo.Equipamento).Reload();
        }
        _devolucoesPendentes.Clear();
    }

    /// <summary>Nenhum equipamento (reparado no local, a recolher ou a abater) pode ser adicionado
    /// sem uma escola selecionada — o equipamento fica sempre ligado à escola da intervenção (ver
    /// <see cref="EquipamentoPickerWindow"/> e <see cref="Guardar"/>). A validação vive aqui, na
    /// camada de comando, e não apenas num IsEnabled de botão, para não poder ser contornada.</summary>
    /// <param name="exigirNaEscola">Repassado ao <see cref="EquipamentoPickerWindow"/> — impede
    /// escolher equipamento que não esteja fisicamente na escola neste momento (ver o comentário
    /// completo desse parâmetro lá). Usado para "reparado no local" e para "a recolher" (só faz
    /// sentido recolher, ou reparar no local, equipamento que está mesmo lá); não para "a abater",
    /// que pode legitimamente já estar na DISIA (ex.: equipamento recolhido para reparação que
    /// afinal se revelou irreparável).</param>
    private void AdicionarLinha(ObservableCollection<LinhaEquipamento> lista, bool exigirNaEscola)
    {
        var escolaId = (CmbEscola.SelectedItem as Escola)?.Id;
        if (escolaId == null)
        {
            MessageBox.Show("Selecione primeiro uma escola antes de adicionar um equipamento à intervenção.",
                "Escola não selecionada", MessageBoxButton.OK, MessageBoxImage.Warning);
            TxtPesquisaEscola.Focus();
            return;
        }

        var idsJaNaLista = _intervencionados.Concat(_recolhidos).Concat(_abatidos).Select(l => l.EquipamentoId);

        var picker = new EquipamentoPickerWindow(escolaId, idsJaNaLista, exigirNaEscola: exigirNaEscola) { Owner = this };
        if (picker.ShowDialog() != true || picker.EquipamentoSelecionado == null) return;

        var eq = picker.EquipamentoSelecionado;
        lista.Add(new LinhaEquipamento
        {
            EquipamentoId = eq.Id,
            NumeroSerie = eq.NumeroSerie,
            NumeroInventario = eq.NumeroInventario,
            Descricao = $"{eq.Tipo} {eq.Marca} {eq.Modelo}".Trim()
        });
        CarregarEquipamentoDaEscola();
    }

    private void AdicionarIntervencionado_Click(object sender, RoutedEventArgs e) => AdicionarLinha(_intervencionados, exigirNaEscola: true);
    private void AdicionarRecolhido_Click(object sender, RoutedEventArgs e) => AdicionarLinha(_recolhidos, exigirNaEscola: true);
    private void AdicionarAbatido_Click(object sender, RoutedEventArgs e) => AdicionarLinha(_abatidos, exigirNaEscola: false);

    private void RemoverLinha(object sender, ObservableCollection<LinhaEquipamento> lista, string tipoRegisto)
    {
        if (sender is not Button { DataContext: LinhaEquipamento linha }) return;

        if (linha.PersistedId != null)
        {
            var confirmar = MessageBox.Show(
                $"Este {tipoRegisto} já está gravado. Deseja mesmo removê-lo? Esta ação apaga o registo definitivamente.",
                "Confirmar remoção", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (confirmar != MessageBoxResult.Yes) return;

            switch (tipoRegisto)
            {
                case "equipamento intervencionado":
                    var ie = App.Db.IntervencaoEquipamentos.Find(linha.PersistedId);
                    if (ie != null) App.Db.IntervencaoEquipamentos.Remove(ie);
                    break;
                case "equipamento recolhido":
                    var r = App.Db.EquipamentosRecolhidos.Find(linha.PersistedId);
                    if (r != null) App.Db.EquipamentosRecolhidos.Remove(r);
                    break;
                case "equipamento abatido":
                    var a = App.Db.EquipamentosAbatidos.Find(linha.PersistedId);
                    if (a != null)
                    {
                        var equipamento = App.Db.Equipamentos.Find(a.EquipamentoId);
                        if (equipamento != null) equipamento.Estado = EstadosEquipamento.EmServico;
                        App.Db.EquipamentosAbatidos.Remove(a);
                    }
                    break;
                case "equipamento novo entregue":
                    // Ao contrário do que fazia sentido quando este equipamento era só "escolhido"
                    // de uma lista, agora é criado como um registo permanente, com a escola já
                    // atribuída pela própria janela "Novo Equipamento" (ver
                    // AdicionarNovoEntregue_Click) — remover esta linha só desfaz o registo de que
                    // a entrega aconteceu NESTA intervenção, nunca a própria atribuição da escola
                    // ao equipamento, que continua válida (o equipamento não deixa de lá estar só
                    // porque se corrigiu a que intervenção pertence este registo).
                    var novo = App.Db.IntervencaoEquipamentosNovos.Find(linha.PersistedId);
                    if (novo != null) App.Db.IntervencaoEquipamentosNovos.Remove(novo);
                    break;
            }
            App.Db.SaveChanges();
        }

        lista.Remove(linha);
        CarregarEquipamentoDaEscola();
    }

    private void RemoverIntervencionado_Click(object sender, RoutedEventArgs e) => RemoverLinha(sender, _intervencionados, "equipamento intervencionado");
    private void RemoverRecolhido_Click(object sender, RoutedEventArgs e) => RemoverLinha(sender, _recolhidos, "equipamento recolhido");
    private void RemoverAbatido_Click(object sender, RoutedEventArgs e) => RemoverLinha(sender, _abatidos, "equipamento abatido");
    private void RemoverNovoEntregue_Click(object sender, RoutedEventArgs e) => RemoverLinha(sender, _novosEntregues, "equipamento novo entregue");

    /// <summary>Equipamento novo, que nunca chegou a ser registado como Equipamento — ao contrário
    /// das outras três listas, aqui não há nada para "escolher" num picker (ver
    /// Views/EquipamentoPickerWindow.xaml.cs): esse equipamento simplesmente ainda não existe na
    /// base de dados. Em vez disso, abre-se o próprio formulário de "Novo Equipamento" (com a
    /// escola desta intervenção já pré-selecionada, para poupar esse passo), onde a característica
    /// "Usar Modelo..." (ver Views/ModelosEquipamentoWindow.xaml.cs) já ajuda a preencher
    /// Marca/Modelo/características rapidamente — só ficam mesmo por escrever os campos únicos de
    /// cada unidade (Nº de Série, Nº de Inventário). O equipamento fica gravado (com a escola já
    /// atribuída, pela própria janela) assim que o formulário é guardado; esta linha só regista,
    /// à parte, que a entrega aconteceu NESTA intervenção.</summary>
    private void AdicionarNovoEntregue_Click(object sender, RoutedEventArgs e)
    {
        if (CmbEscola.SelectedItem is not Escola escola)
        {
            MessageBox.Show("Selecione primeiro uma escola antes de adicionar equipamento novo à intervenção.",
                "Escola não selecionada", MessageBoxButton.OK, MessageBoxImage.Warning);
            TxtPesquisaEscola.Focus();
            return;
        }

        var janela = new EquipamentoEditWindow(null, escolaPreSelecionada: escola) { Owner = this };
        janela.ShowDialog();
        if (!janela.Sucesso || janela.EquipamentoGravado == null) return;

        var eq = janela.EquipamentoGravado;
        _novosEntregues.Add(new LinhaEquipamento
        {
            EquipamentoId = eq.Id,
            NumeroSerie = eq.NumeroSerie,
            NumeroInventario = eq.NumeroInventario,
            Descricao = $"{eq.Tipo} {eq.Marca} {eq.Modelo}".Trim()
        });
    }

    private void Cancelar_Click(object sender, RoutedEventArgs e)
    {
        Sucesso = false;
        Close();
    }

    private void Guardar_Click(object sender, RoutedEventArgs e)
    {
        if (Guardar()) Close();
    }

    private bool Guardar()
    {
        if (CmbEscola.SelectedItem is not Escola escola || string.IsNullOrWhiteSpace(TxtDescricao.Text))
        {
            MessageBox.Show("Selecione a escola e descreva a intervenção.", "Dados incompletos",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        var data = DpData.SelectedDate ?? DateTime.Today;
        var estado = (EstadoIntervencao)(CmbEstado.SelectedItem ?? EstadoIntervencao.Fechada);

        Intervencao intervencao;
        if (_existente == null)
        {
            intervencao = new Intervencao();
            App.Db.Intervencoes.Add(intervencao);
        }
        else
        {
            intervencao = App.Db.Intervencoes.Include(i => i.Categorias).First(i => i.Id == _existente.Id);
            App.Db.IntervencaoCategorias.RemoveRange(intervencao.Categorias);
        }

        intervencao.Data = data;
        intervencao.Mes = data.Month;
        intervencao.Ano = data.Year;
        intervencao.EscolaId = escola.Id;
        intervencao.AgrupamentoId = escola.AgrupamentoId;
        intervencao.Descricao = TxtDescricao.Text.Trim();
        intervencao.NumeroSuporteSiga = string.IsNullOrWhiteSpace(TxtNumeroSuporteSiga.Text) ? null : TxtNumeroSuporteSiga.Text.Trim();
        // "Notas gerais de material" (MaterialRecolhidoAbatido) deixou de ter campo próprio neste
        // formulário — ver IntervencaoEditWindow.xaml — por isso já não é escrito aqui. Uma
        // intervenção antiga com esse campo preenchido por outra via (registo histórico) mantém o
        // valor intacto, precisamente por nunca mais ser tocado a partir daqui.
        intervencao.Estado = estado;
        intervencao.MotivoPendente = estado is EstadoIntervencao.Pendente or EstadoIntervencao.EmEspera
            ? TxtMotivoPendente.Text : null;

        // O utilizador removeu (via botão "✖ Remover associação") um pedido que já estava
        // realmente ligado a esta intervenção — é preciso desfazer o vínculo na base de dados
        // também (não só limpar _pedidoOrigem em memória), ou a resolução de "pedidoLigado" mais
        // abaixo voltaria a encontrá-lo pelo IntervencaoId antigo e a "ressuscitar" a ligação.
        if (_pedidoOrigemInicial != null && _pedidoOrigem == null)
        {
            var pedidoAntigo = App.Db.PedidosIntervencao.Find(_pedidoOrigemInicial.Id);
            if (pedidoAntigo != null && pedidoAntigo.IntervencaoId == intervencao.Id)
                pedidoAntigo.IntervencaoId = null;
            intervencao.PedidoOrigemId = null;
        }

        if (_pedidoOrigem != null && intervencao.PedidoOrigemId == null)
            intervencao.PedidoOrigemId = _pedidoOrigem.Id;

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

        App.Db.SaveChanges();
        _intervencaoIdGuardada = intervencao.Id;
        BtnImprimirPdf.IsEnabled = true;

        // Confirma agora as devoluções feitas com "Devolver à Escola" durante esta sessão de
        // edição (ver DevolverRecolhido_Click) — só chegam aqui, e só ficam realmente gravadas na
        // base de dados, depois de a intervenção em si ter sido gravada com sucesso (ver o
        // comentário completo em _devolucoesPendentes).
        if (_devolucoesPendentes.Count > 0)
        {
            foreach (var registo in _devolucoesPendentes)
                registo.IntervencaoEntregaId = intervencao.Id;
            App.Db.SaveChanges();
            _devolucoesPendentes.Clear();
        }

        foreach (var linha in _intervencionados.Where(l => l.PersistedId == null))
        {
            App.Db.IntervencaoEquipamentos.Add(new IntervencaoEquipamento
            {
                IntervencaoId = intervencao.Id,
                EquipamentoId = linha.EquipamentoId
            });
        }

        var novosRecolhidos = _recolhidos.Where(l => l.PersistedId == null).ToList();
        if (novosRecolhidos.Count > 0)
        {
            // Lógica de recolha centralizada em RecolhaEquipamentoService (cria a Atividade DISIA
            // que agrega a reparação de todo o equipamento recolhido nesta gravação, o registo de
            // EquipamentoRecolhido de cada um, e marca-os como "Recolhido") — reutilizada também em
            // EquipamentoEditWindow quando um equipamento novo é criado já com o estado "Recolhido".
            RecolhaEquipamentoService.RegistarRecolha(
                novosRecolhidos.Select(l => new RecolhaEquipamentoService.EquipamentoARecolher(
                    l.EquipamentoId, l.Descricao, l.NumeroSerie)).ToList(),
                escola, data, intervencao.Id);
        }

        foreach (var linha in _abatidos.Where(l => l.PersistedId == null))
        {
            App.Db.EquipamentosAbatidos.Add(new EquipamentoAbatido
            {
                EquipamentoId = linha.EquipamentoId,
                IntervencaoId = intervencao.Id,
                DataAbate = data,
                Status = "Abatido",
                EscolaOuLocal = escola.Nome,
                DescricaoEquipamento = linha.Descricao,
                NumeroSerie = linha.NumeroSerie,
                NumeroInventario = linha.NumeroInventario
            });

            var equipamento = App.Db.Equipamentos.Find(linha.EquipamentoId);
            if (equipamento != null) equipamento.Estado = EstadosEquipamento.Abatido;

            // Se estava recolhido na DISIA (ex.: sem reparação possível), encerra a recolha
            // pendente — deixa de aparecer em "Equipamento atualmente recolhido desta escola".
            RecolhaEquipamentoService.FecharRecolhasPorAbate(linha.EquipamentoId, data);
        }

        // Equipamento novo entregue e instalado nesta escola pela primeira vez — ver
        // Models/Intervencao.cs (IntervencaoEquipamentoNovo) e AdicionarNovoEntregue_Click. Ao
        // contrário de "intervencionado"/"recolhido"/"abatido", este equipamento é criado (Escola
        // incluída) na própria janela "Novo Equipamento" que o abre — aqui só falta registar que
        // essa entrega aconteceu NESTA intervenção em concreto.
        foreach (var linha in _novosEntregues.Where(l => l.PersistedId == null))
        {
            App.Db.IntervencaoEquipamentosNovos.Add(new IntervencaoEquipamentoNovo
            {
                IntervencaoId = intervencao.Id,
                EquipamentoId = linha.EquipamentoId
            });
        }

        App.Db.SaveChanges();

        var pedidoLigado = _pedidoOrigem != null
            ? App.Db.PedidosIntervencao.First(p => p.Id == _pedidoOrigem.Id)
            : App.Db.PedidosIntervencao.FirstOrDefault(p => p.IntervencaoId == intervencao.Id);

        if (pedidoLigado != null)
        {
            pedidoLigado.IntervencaoId = intervencao.Id;
            if (estado == EstadoIntervencao.Fechada)
            {
                pedidoLigado.Estado = EstadoPedido.Concluido;
                pedidoLigado.DataConclusao ??= DateTime.Today;
            }
            App.Db.SaveChanges();
        }

        if (estado == EstadoIntervencao.Fechada)
        {
            // Compatibilidade com registos criados por versões anteriores, em que a reparação
            // ainda era acompanhada por uma "Intervenção DISIA" (em vez de uma Atividade DISIA).
            var recolhidosDestaIntervencaoDisia = App.Db.EquipamentosRecolhidos
                .Include(r => r.Equipamento)
                .Where(r => r.IntervencaoDisiaId == intervencao.Id && r.DataEntrega == null)
                .ToList();

            foreach (var r in recolhidosDestaIntervencaoDisia)
            {
                r.Estado = EstadosRecolha.AguardaEntrega;
                if (r.Equipamento != null) r.Equipamento.Estado = EstadosEquipamento.AguardaEntrega;
            }

            if (recolhidosDestaIntervencaoDisia.Count > 0) App.Db.SaveChanges();
        }

        AtualizarRecolhidosDaEscola();
        Sucesso = true;
        return true;
    }

    private void ImprimirPdf_Click(object sender, RoutedEventArgs e)
    {
        if (!Guardar()) return;

        var intervencao = App.Db.Intervencoes
            .Include(i => i.Escola).ThenInclude(e => e!.Agrupamento)
            .Include(i => i.Agrupamento)
            .Include(i => i.Categorias).ThenInclude(c => c.Categoria)
            .Include(i => i.Categorias).ThenInclude(c => c.SubCategoria)
            .Include(i => i.EquipamentosIntervencionados).ThenInclude(ie => ie.Equipamento)
            .First(i => i.Id == _intervencaoIdGuardada);

        var recolhidosDaIntervencao = App.Db.EquipamentosRecolhidos
            .Include(r => r.Equipamento)
            .Where(r => r.IntervencaoId == intervencao.Id || r.IntervencaoDisiaId == intervencao.Id)
            .ToList();

        var abatidosDaIntervencao = App.Db.EquipamentosAbatidos
            .Include(a => a.Equipamento)
            .Where(a => a.IntervencaoId == intervencao.Id)
            .ToList();

        // Equipamento devolvido à escola DURANTE esta intervenção (ver DevolverRecolhido_Click) —
        // note-se que "IntervencaoEntregaId" (a entrega) é um campo distinto de "IntervencaoId"
        // acima (a recolha original, possivelmente noutra intervenção); um mesmo registo de
        // EquipamentoRecolhido pode por isso aparecer em ambas as listas, se tiver sido recolhido
        // E devolvido na mesma intervenção.
        var devolvidosDaIntervencao = App.Db.EquipamentosRecolhidos
            .Include(r => r.Equipamento)
            .Where(r => r.IntervencaoEntregaId == intervencao.Id)
            .ToList();

        var novosEntreguesDaIntervencao = App.Db.IntervencaoEquipamentosNovos
            .Include(n => n.Equipamento)
            .Where(n => n.IntervencaoId == intervencao.Id)
            .ToList();

        var dialog = new SaveFileDialog
        {
            Title = "Guardar relatório da intervenção",
            Filter = "Documento PDF (*.pdf)|*.pdf",
            FileName = $"Intervencao_{intervencao.Escola?.Nome}_{intervencao.Data:yyyyMMdd}.pdf"
        };
        if (dialog.ShowDialog() != true) return;

        try
        {
            new IntervencaoPdfService().Gerar(intervencao, recolhidosDaIntervencao, abatidosDaIntervencao,
                devolvidosDaIntervencao, novosEntreguesDaIntervencao, dialog.FileName);
            var abrir = MessageBox.Show("PDF gerado com sucesso. Deseja abri-lo agora?", "Concluído",
                MessageBoxButton.YesNo, MessageBoxImage.Information);
            if (abrir == MessageBoxResult.Yes)
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dialog.FileName) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Erro ao gerar o PDF:\n{ex.Message}", "Erro", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // =========================================================================
    // v16.35: "Equipamento desta escola" — juntar à intervenção com um clique
    // =========================================================================

    private List<LinhaEquipamentoGaveta> _equipEscola = new();

    private void CarregarEquipamentoDaEscola()
    {
        if (ListaEquipEscola == null) return;
        if (CmbEscola.SelectedItem is not Escola escola)
        {
            _equipEscola = new();
            AplicarFiltroEquipEscola();
            return;
        }
        var naIntervencao = _intervencionados.Concat(_recolhidos).Concat(_abatidos).Concat(_novosEntregues)
            .Select(l => l.EquipamentoId).ToHashSet();
        var emRecolha = App.Db.EquipamentosRecolhidos
            .Where(r => r.Estado != EstadosRecolha.Entregue && r.Estado != EstadosRecolha.Abatido)
            .Select(r => r.EquipamentoId).ToHashSet();
        _equipEscola = App.Db.Equipamentos
            .Where(x => x.EscolaId == escola.Id && x.Estado != EstadosEquipamento.Abatido)
            .OrderBy(x => x.Tipo).ThenBy(x => x.Marca).ToList()
            .Select(x => naIntervencao.Contains(x.Id)
                ? new LinhaEquipamentoGaveta { Equipamento = x, Disponivel = false, Nota = "  · já na intervenção" }
                : emRecolha.Contains(x.Id)
                    ? new LinhaEquipamentoGaveta { Equipamento = x, Nota = "  · recolhido na DISIA" }
                    : new LinhaEquipamentoGaveta { Equipamento = x })
            .ToList();
        TxtCabecalhoEquipEscola.Text = $"Equipamento desta escola · {_equipEscola.Count}";
        AplicarFiltroEquipEscola();
    }

    private void AplicarFiltroEquipEscola()
    {
        var termo = TxtFiltroEquipEscola.Text.Trim();
        var visiveis = _equipEscola.Where(l => l.Corresponde(termo)).ToList();
        ListaEquipEscola.ItemsSource = visiveis;
        TxtSemEquipEscola.Text = CmbEscola.SelectedItem is not Escola ? "Escolha a escola para ver o seu equipamento."
            : _equipEscola.Count == 0 ? "Esta escola não tem equipamento registado no inventário." : "Nenhum equipamento corresponde ao filtro.";
        TxtSemEquipEscola.Visibility = visiveis.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void TxtFiltroEquipEscola_TextChanged(object sender, TextChangedEventArgs e) => AplicarFiltroEquipEscola();

    private void JuntarDaEscola(object sender, ObservableCollection<LinhaEquipamento> lista)
    {
        if ((sender as FrameworkElement)?.DataContext is not LinhaEquipamentoGaveta { Disponivel: true } linha) return;
        var eq = linha.Equipamento;
        if (_intervencionados.Concat(_recolhidos).Concat(_abatidos).Any(l => l.EquipamentoId == eq.Id)) return;
        lista.Add(new LinhaEquipamento
        {
            EquipamentoId = eq.Id,
            NumeroSerie = eq.NumeroSerie ?? "",
            NumeroInventario = eq.NumeroInventario ?? "",
            Descricao = $"{eq.Tipo} {eq.Marca} {eq.Modelo}".Trim()
        });
        CarregarEquipamentoDaEscola();
    }

    private void EquipEscolaLocal_Click(object sender, RoutedEventArgs e) => JuntarDaEscola(sender, _intervencionados);
    private void EquipEscolaRecolher_Click(object sender, RoutedEventArgs e) => JuntarDaEscola(sender, _recolhidos);
    private void EquipEscolaAbater_Click(object sender, RoutedEventArgs e) => JuntarDaEscola(sender, _abatidos);

    // =========================================================================
    // v16.36: novo desenho — números do cabeçalho, motivo e remoção nas listas em cartão
    // =========================================================================

    private void AtualizarKpisIntervencao()
    {
        if (KpiIntEquip == null) return;
        var total = _intervencionados.Count + _recolhidos.Count + _abatidos.Count + _novosEntregues.Count;
        KpiIntEquip.Valor = total.ToString();
        TxtTotalEquipEnvolvido.Text = total.ToString();
        KpiIntCategorias.Valor = _checkBoxesCategorias.Count(cb => cb.IsChecked == true).ToString();
        KpiIntRecolhidos.Valor = CmbEscola.SelectedItem == null ? "—" : ListaRecolhidosEscola.Items.Count.ToString();
    }

    private void AtualizarMotivo()
    {
        if (PainelMotivo == null) return;
        PainelMotivo.Visibility = CmbEstado.SelectedItem is EstadoIntervencao.Pendente or EstadoIntervencao.EmEspera
                                  || !string.IsNullOrWhiteSpace(TxtMotivoPendente.Text)
            ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>✕ de uma linha nas listas em cartão — descobre a que lista pertence.</summary>
    private void RemoverLinhaEquip_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not LinhaEquipamento linha) return;
        if (_intervencionados.Contains(linha)) RemoverIntervencionado_Click(sender, e);
        else if (_recolhidos.Contains(linha)) RemoverRecolhido_Click(sender, e);
        else if (_abatidos.Contains(linha)) RemoverAbatido_Click(sender, e);
        else if (_novosEntregues.Contains(linha)) RemoverNovoEntregue_Click(sender, e);
    }
}
