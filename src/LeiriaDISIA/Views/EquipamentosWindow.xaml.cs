using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using LeiriaDISIA.Models;
using LeiriaDISIA.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Win32;
// A grelha de equipamento nesta janela tem x:Name="Grid" (ver Views/EquipamentosWindow.xaml), o
// que "esconde" o nome do tipo System.Windows.Controls.Grid dentro desta classe — qualquer
// referência nua a "Grid" resolve sempre para esse controlo (o campo gerado pelo x:Name), nunca
// para o tipo, mesmo em métodos estáticos (CS0120: "An object reference is required..."). Alias
// próprio para poder continuar a usar o painel de layout Grid em código (ver
// ConstruirBarraDistribuicao) sem qualificar o nome completo em cada utilização.
using WpfGrid = System.Windows.Controls.Grid;

namespace LeiriaDISIA.Views;

public partial class EquipamentosWindow : Window
{
    private List<Equipamento> _todos = new();

    /// <summary>Lista atualmente visível na DataGrid (já com o filtro/pesquisa aplicado). Guardada
    /// à parte para que o painel de resumo (cartões + gauges de obsolescência) seja calculado
    /// sobre exatamente os mesmos dados da grelha, sem repetir consultas à base de dados.</summary>
    private List<Equipamento> _visiveis = new();

    /// <summary>Capturado uma única vez no construtor (ver Services.JanelaCompactaService) — usado
    /// tanto para a escolha original entre os painéis Normal/Compacto da Obsolescência como, agora,
    /// pelas secções de distribuição dinâmica ("Sistemas Operativos", "Armazenamento" — cada uma
    /// decide sozinha, em código, entre gauges e barras finas, ver AtualizarDistribuicaoPorCampo),
    /// já que estas são únicas e não têm uma versão Compacta separada no XAML.</summary>
    private bool _modoCompacto;

    public EquipamentosWindow()
    {
        InitializeComponent();
        // Perfil Guest (Services/SessaoAtual.PodeEditar): acesso só de leitura a este módulo -
        // ver Services/PermissoesService.cs.
        LeiriaDISIA.Services.PermissoesService.AplicarSomenteLeituraSeGuest(BtnInserir);

        // O cabeçalho (cartões-resumo + gauges + legendas) tem um tamanho natural fixo (não muda
        // com o tamanho do ecrã), pensado para um monitor normal — em ecrãs mais baixos (ex.:
        // portáteis de 13"), reservar-lhe sempre metade da altura disponível (com um mínimo de
        // 280px, para não ficar ridiculamente pequeno nem em ecrãs minúsculos) garante que sobra
        // sempre espaço a sério para a lista de equipamento por baixo, com o cabeçalho a ganhar
        // scroll próprio se não couber tudo. Em monitores normais/grandes, o cabeçalho cabe
        // confortavelmente dentro desse teto e continua a aparecer por completo, sem scroll.
// v16.26: ScrollCabecalho.MaxHeight = Math.Max(280, SystemParameters.WorkArea.Height * 0.5);

        Recarregar();
    }

    private void MenuPrincipal_Click(object sender, RoutedEventArgs e) => Close();

    private void Recarregar()
    {
        _todos = App.Db.Equipamentos.Include(e => e.Escola).ThenInclude(esc => esc!.Agrupamento).OrderByDescending(e => e.Id).ToList();
        AplicarFiltro();
    }

    private void AplicarFiltro()
    {
        var termo = TxtPesquisa?.Text?.Trim();
        var base_ = string.IsNullOrWhiteSpace(termo)
            ? _todos
            : _todos.Where(e =>
                e.NumeroSerie.Contains(termo, StringComparison.OrdinalIgnoreCase) ||
                e.NumeroInventario.Contains(termo, StringComparison.OrdinalIgnoreCase) ||
                (e.Tipo?.Contains(termo, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (e.Marca?.Contains(termo, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (e.Modelo?.Contains(termo, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (e.Escola?.Nome.Contains(termo, StringComparison.OrdinalIgnoreCase) ?? false)
            ).ToList();

        // v16.43: filtro rápido de obsolescência (barra de ferramentas) e de tipo (faixa de tipos).
        if (_filtroObsolescencia is { } nivel)
            base_ = base_.Where(e => e.Obsolescencia.Nivel == nivel).ToList();
        AtualizarFaixaTipos(base_);
        _visiveis = _filtroTipo == null
            ? base_
            : base_.Where(e => string.Equals((e.Tipo ?? "").Trim(), _filtroTipo, StringComparison.OrdinalIgnoreCase)).ToList();

        Grid.ItemsSource = _visiveis;
        AtualizarResumo(_visiveis);
        AtualizarPainelModerno();
        CartaoDestaques.Visibility = PainelMaisIntervencionado.Visibility == Visibility.Visible
            || PainelEscolaMaisIntervencionada.Visibility == Visibility.Visible
            || PainelAgrupamentoMaisIntervencionado.Visibility == Visibility.Visible ? Visibility.Visible : Visibility.Collapsed;

        TxtCabecalhoLista.Text = _filtroTipo == null ? "Equipamento" : $"Equipamento · {_filtroTipo}";
        TxtChipEquipamentos.Text = _visiveis.Count == 1 ? "1 equipamento" : $"{_visiveis.Count:N0} equipamentos";
        var nEscolas = _visiveis.Where(e => e.EscolaId != null).Select(e => e.EscolaId).Distinct().Count();
        TxtChipEscolas.Text = nEscolas == 1 ? "1 escola" : $"{nEscolas} escolas";
        var nObsoletos = _visiveis.Count(e => e.Obsolescencia.Nivel == NivelObsolescencia.Obsoleto);
        TxtChipObsoletos.Text = nObsoletos == 1 ? "1 obsoleto" : $"{nObsoletos} obsoletos";
    }

    // =========================================================================
    // v16.43: faixa de tipos e filtro de obsolescência
    // =========================================================================

    private string? _filtroTipo;
    private NivelObsolescencia? _filtroObsolescencia;
    private bool _aAtualizarFaixa;

    private void FiltroObs_Checked(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded && _todos.Count == 0) return;
        _filtroObsolescencia = sender == FiltroObsAtual ? NivelObsolescencia.Atual
            : sender == FiltroObsMonitorizar ? NivelObsolescencia.AMonitorizar
            : sender == FiltroObsObsoleto ? NivelObsolescencia.Obsoleto
            : sender == FiltroObsSemDados ? NivelObsolescencia.SemDados
            : null;
        AplicarFiltro();
    }

    private void AtualizarFaixaTipos(List<Equipamento> base_)
    {
        if (FaixaTipos == null) return;
        var grupos = base_.GroupBy(e => string.IsNullOrWhiteSpace(e.Tipo) ? "Outro" : e.Tipo!.Trim())
            .Select(g => (Tipo: g.Key, Total: g.Count()))
            .OrderByDescending(g => g.Total).ToList();
        // um tipo escolhido que deixou de existir com os outros filtros continua na faixa (a 0)
        if (_filtroTipo != null && !grupos.Any(g => g.Tipo.Equals(_filtroTipo, StringComparison.OrdinalIgnoreCase)))
            grupos.Add((_filtroTipo, 0));

        _aAtualizarFaixa = true;
        FaixaTipos.Children.Clear();
        FaixaTipos.Children.Add(CriarPastilhaTipo(null, "Todos", base_.Count, "lista", "roxo"));
        foreach (var (tipo, total) in grupos)
            FaixaTipos.Children.Add(CriarPastilhaTipo(tipo, tipo, total, IconeEquipamento.Para(tipo), IconeEquipamento.CorPara(tipo)));
        _aAtualizarFaixa = false;
    }

    private RadioButton CriarPastilhaTipo(string? tipo, string rotulo, int total, string icone, string cor)
    {
        var conteudo = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
        conteudo.Children.Add(new IconeTile { Nome = icone, Cor = cor, Tamanho = 30, Margin = new Thickness(0, 0, 9, 0) });
        var textos = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        textos.Children.Add(new TextBlock { Text = total.ToString("N0", PtModerno), FontSize = 16, FontWeight = FontWeights.ExtraBold });
        textos.Children.Add(new TextBlock { Text = rotulo, FontSize = 11, Opacity = 0.8, MaxWidth = 150, TextTrimming = TextTrimming.CharacterEllipsis });
        conteudo.Children.Add(textos);

        var botao = new RadioButton
        {
            Content = conteudo, GroupName = "FaixaTipos", Margin = new Thickness(0, 0, 8, 8), ToolTip = rotulo,
            IsChecked = string.Equals(tipo, _filtroTipo, StringComparison.OrdinalIgnoreCase)
        };
        botao.SetResourceReference(StyleProperty, "PastilhaTipo");
        botao.Checked += (_, _) =>
        {
            if (_aAtualizarFaixa) return;
            _filtroTipo = tipo;
            // adia o recálculo para depois do clique (a faixa é reconstruída por AplicarFiltro)
            Dispatcher.BeginInvoke(new Action(AplicarFiltro));
        };
        return botao;
    }

    /// <summary>Atualiza o painel de resumo acima da DataGrid (cartões com totais dos principais
    /// tipos de equipamento + gauges com a distribuição percentual de obsolescência), a partir da
    /// MESMA lista já filtrada que alimenta a DataGrid — para os valores respeitarem sempre a
    /// pesquisa/filtro ativo, sem qualquer consulta adicional à base de dados.
    ///
    /// Os quatro tipos de equipamento e os três níveis de obsolescência usam exatamente os
    /// valores/nomes já existentes na aplicação: os tipos são os seedados em
    /// Data/DbInitializer.cs (grupo <see cref="GruposValorFixo.TipoEquipamento"/>, geridos em
    /// Administração → Dados Fixos) e os níveis vêm de <see cref="Equipamento.Obsolescencia"/>
    /// (ver <see cref="ObsolescenciaService"/>), a mesma classificação já usada no badge de
    /// "Obsolescência" da própria DataGrid.
    ///
    /// Os gauges reutilizam tal e qual o gauge circular já usado no Dashboard (mesmo controlo,
    /// mesmas cores/estilo) — ver <see cref="DashboardView.ConstruirGaugePercentagem"/>.</summary>
    private void AtualizarResumo(List<Equipamento> visiveis)
    {
        // ---- Linha 1: total geral + totais dos principais tipos de equipamento ----
        TxtTotalGeral.Text = visiveis.Count.ToString();
        TxtTotalSecretaria.Text = visiveis.Count(e => TipoEquivale(e.Tipo, "Computador de Secretária")).ToString();
        TxtTotalPortateis.Text = visiveis.Count(e => TipoEquivale(e.Tipo, "Portátil")).ToString();
        // "Access Point" usa Contains em vez de TipoEquivale (igualdade exata) porque o tipo
        // configurado em Dados Fixos pode legitimamente ter texto adicional a seguir (ex.: "Access
        // Points / Antena", tal como está configurado nesta instalação) — com igualdade exata, este
        // cartão ficava sempre a 0, mesmo havendo equipamento desse tipo visível na grelha por baixo.
        TxtTotalAccessPoints.Text = visiveis.Count(e => TipoContem(e.Tipo, "Access Point")).ToString();
        TxtTotalSwitches.Text = visiveis.Count(e => TipoEquivale(e.Tipo, "Switch")).ToString();

        AtualizarMaisIntervencionado(visiveis);

        // ---- Linha 2: gauges de obsolescência (% sobre o total de equipamento visível) ----
        var total = visiveis.Count;
        var totalAtual = visiveis.Count(e => e.Obsolescencia.Nivel == NivelObsolescencia.Atual);
        var totalMonitorizar = visiveis.Count(e => e.Obsolescencia.Nivel == NivelObsolescencia.AMonitorizar);
        var totalObsoleto = visiveis.Count(e => e.Obsolescencia.Nivel == NivelObsolescencia.Obsoleto);

        TxtTotalObsolescencia.Text = total == 0
            ? "Sem equipamento a apresentar"
            : $"Nível de obsolescência de {total:N0} equipamentos";
        var semDados = total - totalAtual - totalMonitorizar - totalObsoleto;
        var niveis = new List<(string, double, string)>
        {
            ("Atual", totalAtual, "#22C55E"), ("A monitorizar", totalMonitorizar, "#F59E0B"),
            ("Obsoleto", totalObsoleto, "#EF4444"), ("Sem dados", semDados, "#94A3B8")
        };
        SegmentosObsolescencia.Definir(niveis);
        BarrasObsolescencia.Definir(niveis, formatar: v => total == 0 ? "0" : $"{v:0}  ·  {v * 100 / total:0}%");

        AtualizarDistribuicaoPorCampo(visiveis, e => e.SistemaOperativo,
            BarrasSistemaOperativo, SegmentosSistemaOperativo, TxtTotalSistemasOperativos, TxtSemSistemasOperativos, "com sistema operativo");
        AtualizarDistribuicaoPorCampo(visiveis, e => e.TipoDisco,
            BarrasArmazenamento, SegmentosArmazenamento, TxtTotalArmazenamento, TxtSemArmazenamento, "com tipo de disco");
    }

    /// <summary>Cores usadas, por ordem, para os gauges/barras de distribuição dinâmica (Sistemas
    /// Operativos, Armazenamento, ...) — ao contrário da Obsolescência (sempre 3 níveis fixos, com
    /// cores fixas), o nº de valores distintos varia consoante o parque real, por isso não há uma
    /// cor "própria" de cada valor: usa-se sempre a próxima cor desta paleta, pela ordem em que
    /// aparecem (do mais para o menos comum), com "Outros" a ficar sempre em cinzento. Mesmos tons
    /// já usados noutros gráficos com categorias dinâmicas na aplicação (ver PaletaCategorias em
    /// Services/RelatorioService.cs).</summary>
    private static readonly string[] PaletaDistribuicaoDinamica =
    {
        "#1D4ED8", "#D97706", "#15803D", "#B91C1C", "#7E22CE", "#0F766E", "#BE185D", "#0369A1"
    };

    /// <summary>Agrupa o equipamento visível pelo valor devolvido por <paramref name="obterValor"/>
    /// (ex.: Sistema Operativo, Tipo de Disco) e desenha um gauge — ou, em Modo Compacto, uma barra
    /// fina — por cada valor distinto encontrado, com a % sobre o total de equipamento COM esse
    /// campo preenchido (não sobre o total geral de equipamento visível, que incluiria equipamento
    /// para o qual o campo nunca se aplica — ex.: um monitor não tem Sistema Operativo nem Tipo de
    /// Disco — e que por isso diluiria as percentagens sem necessidade). Para não sobrecarregar o
    /// painel com valores residuais (ex.: um único disco de um tipo raro já fora de uso), só os 6
    /// mais comuns aparecem individualmente — o resto (se houver) é somado num único "Outros".
    ///
    /// Partilhado entre "Sistemas Operativos" e "Armazenamento" (ver chamadas em
    /// AtualizarResumo) — parametrizado pelo campo a extrair e pelos controlos de destino, em vez
    /// de duas cópias quase iguais deste método. Ao contrário da Obsolescência (sempre 3 níveis
    /// fixos, já declarados no XAML), o número de valores distintos varia consoante o parque real,
    /// por isso os gauges/barras são construídos aqui, dinamicamente, em vez de existirem já fixos
    /// no XAML.</summary>
    private void AtualizarDistribuicaoPorCampo(List<Equipamento> visiveis, Func<Equipamento, string?> obterValor,
        BarrasHorizontais barras, BarraSegmentada segmentos, TextBlock txtTotal, TextBlock txtSemDados, string descricaoCampo)
    {
        const int maximoIndividual = 6;

        var comValor = visiveis
            .Select(obterValor)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Select(v => v!.Trim())
            .ToList();
        var total = comValor.Count;

        var grupos = comValor
            .GroupBy(v => v)
            .Select(g => (Nome: g.Key, Total: g.Count()))
            .OrderByDescending(g => g.Total)
            .ToList();

        if (grupos.Count > maximoIndividual)
        {
            var principais = grupos.Take(maximoIndividual).ToList();
            var restantes = grupos.Skip(maximoIndividual).Sum(g => g.Total);
            principais.Add(("Outros", restantes));
            grupos = principais;
        }

        txtTotal.Text = total == 0
            ? "Sem equipamento a apresentar"
            : $"{total:N0} equipamentos {descricaoCampo}";
        txtSemDados.Visibility = total == 0 ? Visibility.Visible : Visibility.Collapsed;

        var itens = grupos.Select((g, i) => (g.Nome, (double)g.Total,
            g.Nome == "Outros" ? "#9CA3AF" : PaletaDistribuicaoDinamica[i % PaletaDistribuicaoDinamica.Length])).ToList();
        segmentos.Definir(itens);
        barras.Definir(itens, formatar: v => total == 0 ? "0" : $"{v:0}  ·  {v * 100 / total:0}%");
    }

    /// <summary>Constrói uma linha "nome + barra fina + x/total" para o Modo Compacto das secções
    /// de distribuição dinâmica ("Sistemas Operativos", "Armazenamento") — mesmo estilo visual das
    /// barras finas já usadas na versão compacta da Obsolescência (ver PainelObsolescenciaCompacto
    /// no XAML), mas montada em código porque o número de valores distintos é dinâmico (ali são
    /// sempre 3 barras fixas, declaradas no XAML).</summary>
    private static WpfGrid ConstruirBarraDistribuicao(string nome, int parcela, int total, string corHex)
    {
        var linha = new WpfGrid { Width = 260, Margin = new Thickness(0, 0, 0, 6) };
        linha.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
        linha.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        linha.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });

        var txtNome = new TextBlock
        {
            Text = nome, VerticalAlignment = VerticalAlignment.Center, FontSize = 12,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        WpfGrid.SetColumn(txtNome, 0);

        var percentagem = total == 0 ? 0 : parcela * 100.0 / total;
        var barraContainer = new WpfGrid { Height = 6, Margin = new Thickness(8, 0, 8, 0) };
        WpfGrid.SetColumn(barraContainer, 1);
        barraContainer.Children.Add(new Border { CornerRadius = new CornerRadius(3) }.ComCor(Border.BackgroundProperty, "BrushTrack"));
        var barraInterna = new WpfGrid();
        barraInterna.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(percentagem, GridUnitType.Star) });
        barraInterna.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100 - percentagem, GridUnitType.Star) });
        var barraCheia = new Border
        {
            Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(corHex)!),
            CornerRadius = new CornerRadius(3)
        };
        WpfGrid.SetColumn(barraCheia, 0);
        barraInterna.Children.Add(barraCheia);
        barraContainer.Children.Add(barraInterna);

        var txtValor = new TextBlock
        {
            Text = $"{parcela} / {total}", FontSize = 11, VerticalAlignment = VerticalAlignment.Center,
        }.ComCor(TextBlock.ForegroundProperty, "BrushTextSecondary");
        WpfGrid.SetColumn(txtValor, 2);

        linha.Children.Add(txtNome);
        linha.Children.Add(barraContainer);
        linha.Children.Add(txtValor);
        return linha;
    }

    /// <summary>Ajusta a largura preenchida de uma barra fina do painel compacto de obsolescência
    /// (ver <see cref="AtualizarResumo"/>) para refletir a percentagem de <paramref name="parcela"/>
    /// sobre <paramref name="total"/>, e atualiza o texto "x / total" ao lado.</summary>
    private static void AtualizarBarraCompacta(ColumnDefinition colCheia, ColumnDefinition colVazia, TextBlock txt, int parcela, int total)
    {
        var percentagem = total == 0 ? 0 : (parcela * 100.0 / total);
        colCheia.Width = new GridLength(percentagem, GridUnitType.Star);
        colVazia.Width = new GridLength(100 - percentagem, GridUnitType.Star);
        txt.Text = $"{parcela} / {total}";
    }

    /// <summary>Compara o "Tipo" de um equipamento com um dos valores fixos seedados para o grupo
    /// <see cref="GruposValorFixo.TipoEquipamento"/> (ver Data/DbInitializer.cs), ignorando
    /// diferenças de maiúsculas/minúsculas — para não deixar de contar um equipamento só porque o
    /// texto foi escrito com uma capitalização ligeiramente diferente.</summary>
    private static bool TipoEquivale(string? tipo, string alvo) =>
        !string.IsNullOrWhiteSpace(tipo) && tipo.Equals(alvo, StringComparison.OrdinalIgnoreCase);

    /// <summary>Variante de <see cref="TipoEquivale"/> que verifica se o Tipo CONTÉM o trecho
    /// indicado, em vez de ser exatamente igual — usada para tipos cujo nome configurado em Dados
    /// Fixos pode legitimamente incluir texto adicional (ex.: "Access Points / Antena").</summary>
    private static bool TipoContem(string? tipo, string trecho) =>
        !string.IsNullOrWhiteSpace(tipo) && tipo.Contains(trecho, StringComparison.OrdinalIgnoreCase);

    /// <summary>Encontra, dentro da lista visível, o equipamento com mais intervenções somando as
    /// mesmas duas fontes já usadas no contador individual "Nº de Vezes Intervencionado" de cada
    /// equipamento (ver EquipamentoEditWindow.xaml.cs → CarregarHistoricoIntervencoes): intervenções
    /// no local (IntervencaoEquipamentos) e recolhas para a DISIA (EquipamentosRecolhidos). Os dois
    /// totais são pré-calculados de uma só vez por tabela (GroupBy), em vez de uma consulta por
    /// equipamento, para não repetir consultas à base de dados desnecessariamente com listas
    /// grandes.</summary>
    private void AtualizarMaisIntervencionado(List<Equipamento> visiveis)
    {
        if (visiveis.Count == 0) { PainelMaisIntervencionado.Visibility = Visibility.Collapsed; PainelEscolaMaisIntervencionada.Visibility = Visibility.Collapsed; PainelAgrupamentoMaisIntervencionado.Visibility = Visibility.Collapsed; return; }

        var idsVisiveis = visiveis.Select(e => e.Id).ToHashSet();

        var porLocal = App.Db.IntervencaoEquipamentos
            .Where(ie => idsVisiveis.Contains(ie.EquipamentoId))
            .GroupBy(ie => ie.EquipamentoId)
            .Select(g => new { EquipamentoId = g.Key, Total = g.Count() })
            .ToDictionary(x => x.EquipamentoId, x => x.Total);

        var porRecolha = App.Db.EquipamentosRecolhidos
            .Where(r => idsVisiveis.Contains(r.EquipamentoId))
            .GroupBy(r => r.EquipamentoId)
            .Select(g => new { EquipamentoId = g.Key, Total = g.Count() })
            .ToDictionary(x => x.EquipamentoId, x => x.Total);

        // Total de intervenções por equipamento — não inclui nenhuma restrição de data (todos os
        // anos, sempre) — usado apenas para o destaque do EQUIPAMENTO em concreto, que só pode
        // contar intervenções com esse equipamento associado (é isso que está a comparar).
        var totalPorEquipamento = visiveis
            .Select(e => new { Equipamento = e, Total = porLocal.GetValueOrDefault(e.Id) + porRecolha.GetValueOrDefault(e.Id) })
            .Where(x => x.Total > 0)
            .ToList();

        if (totalPorEquipamento.Count == 0)
        {
            PainelMaisIntervencionado.Visibility = Visibility.Collapsed;
            return;
        }

        PainelMaisIntervencionado.Visibility = Visibility.Visible;

        var maisIntervencionado = totalPorEquipamento.OrderByDescending(x => x.Total).First();
        var eq = maisIntervencionado.Equipamento;
        var vezesEquipamento = maisIntervencionado.Total == 1 ? "1 intervenção" : $"{maisIntervencionado.Total} intervenções";
        TxtMaisIntervencionado.Text = $"{eq.NumeroSerie} — {eq.Tipo} ({eq.Escola?.Nome ?? "sem escola associada"}) — {vezesEquipamento}";

        // Escola/Agrupamento com mais equipamentos intervencionados: soma o total já calculado
        // acima por equipamento (porLocal + porRecolha), agrupado por escola/agrupamento — não
        // conta equipamentos distintos, soma mesmo o total de intervenções em equipamento: uma
        // intervenção que tenha tocado em 10 computadores diferentes nessa escola conta 10 (porque
        // é isso que fica registado em Intervencao → Equipamentos dessa intervenção), e um mesmo
        // equipamento intervencionado em 5 visitas distintas também conta 5. Só entram equipamentos
        // com intervenções associadas (o mesmo "totalPorEquipamento" já filtrado acima) — por isso
        // esta contagem é sempre só sobre EQUIPAMENTO, nunca sobre intervenções gerais sem nenhum
        // equipamento associado.
        var escolaMaisIntervencionada = totalPorEquipamento
            .Where(x => x.Equipamento.EscolaId != null)
            .GroupBy(x => x.Equipamento.EscolaId!.Value)
            .Select(g => new { Escola = g.First().Equipamento.Escola!, Total = g.Sum(x => x.Total) })
            .OrderByDescending(x => x.Total)
            .FirstOrDefault();

        if (escolaMaisIntervencionada != null)
        {
            var vezesEscola = escolaMaisIntervencionada.Total == 1 ? "1 equipamento intervencionado" : $"{escolaMaisIntervencionada.Total} equipamentos intervencionados";
            TxtEscolaMaisIntervencionada.Text = $"{escolaMaisIntervencionada.Escola.Nome} — {vezesEscola}";
            PainelEscolaMaisIntervencionada.Visibility = Visibility.Visible;
        }
        else
        {
            PainelEscolaMaisIntervencionada.Visibility = Visibility.Collapsed;
        }

        // Agrupamento com mais equipamentos intervencionados: idem, agora agrupado pelo
        // agrupamento da escola de cada equipamento.
        var agrupamentoMaisIntervencionado = totalPorEquipamento
            .Where(x => x.Equipamento.Escola?.AgrupamentoId != null)
            .GroupBy(x => x.Equipamento.Escola!.AgrupamentoId!.Value)
            .Select(g => new { Agrupamento = g.First().Equipamento.Escola!.Agrupamento!, Total = g.Sum(x => x.Total) })
            .OrderByDescending(x => x.Total)
            .FirstOrDefault();

        if (agrupamentoMaisIntervencionado != null)
        {
            var vezesAgrupamento = agrupamentoMaisIntervencionado.Total == 1 ? "1 equipamento intervencionado" : $"{agrupamentoMaisIntervencionado.Total} equipamentos intervencionados";
            TxtAgrupamentoMaisIntervencionado.Text = $"{agrupamentoMaisIntervencionado.Agrupamento.Nome} — {vezesAgrupamento}";
            PainelAgrupamentoMaisIntervencionado.Visibility = Visibility.Visible;
        }
        else
        {
            PainelAgrupamentoMaisIntervencionado.Visibility = Visibility.Collapsed;
        }
    }

    private void Filtro_Changed(object sender, TextChangedEventArgs e) => AplicarFiltro();

    private void Inserir_Click(object sender, RoutedEventArgs e)
    {
        var janela = new EquipamentoEditWindow(null) { Owner = this };
        janela.ShowDialog();
        if (janela.Sucesso) Recarregar();
    }

    private void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (Grid.SelectedItem is not Equipamento equipamento) return;

        var janela = new EquipamentoEditWindow(equipamento) { Owner = this };
        janela.ShowDialog();
        if (janela.Sucesso) Recarregar();
    }

    private void Relatorio_Click(object sender, RoutedEventArgs e)
    {
        // (1.1) O relatório do módulo reflete exatamente o que está a ser visto na grelha — se
        // houver uma pesquisa/filtro ativo, só esse subconjunto entra no relatório. Sem isto,
        // "Relatório do Módulo" gerava sempre o inventário completo, independentemente do que
        // estava filtrado no ecrã, o que não corresponde ao que o botão sugere.
        if (_visiveis.Count == 0)
        {
            MessageBox.Show("Não existem equipamentos a corresponder ao filtro atual para incluir no relatório.",
                "Sem dados para o relatório", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "Guardar relatório de equipamento informático",
            Filter = "Ficheiro PDF (*.pdf)|*.pdf",
            FileName = $"Lista_Equipamento_Informatico_{DateTime.Today:yyyyMMdd}.pdf"
        };
        if (dialog.ShowDialog() != true) return;

        try
        {
            var servico = new LeiriaDISIA.Services.RelatorioService(App.Db);
            servico.GerarListaEquipamento(dialog.FileName, _visiveis.Select(eq => eq.Id).ToList());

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

    // Item 3.3: aberta a partir daqui (e não de um hipotético "Relatórios → Equipamentos" central,
    // que não existe nesta aplicação — cada módulo tem o seu próprio botão de relatório) porque é
    // exatamente aqui que o utilizador já está no contexto de um equipamento/escola específicos
    // (pode inclusive já ter pesquisado por uma escola em TxtPesquisa antes de clicar), o que
    // corresponde à preferência indicada: "preferencialmente no módulo Equipamentos Informáticos,
    // se o utilizador puder selecionar uma escola/contexto antes de gerar".
    private void FolhaInventario_Click(object sender, RoutedEventArgs e)
    {
        var janela = new FolhaInventarioWindow { Owner = this };
        janela.ShowDialog();
    }

    private void ModelosEquipamento_Click(object sender, RoutedEventArgs e)
    {
        var janela = new ModelosEquipamentoWindow { Owner = this };
        janela.ShowDialog();
    }


    private static readonly System.Globalization.CultureInfo PtModerno = new("pt-PT");

    /// <summary>v16.26: indicadores da coluna lateral (novo layout).</summary>
    private void AtualizarPainelModerno()
    {
        try
        {
            var cores = new[] { "roxo", "azul", "turquesa", "ambar", "indigo", "rosa", "verde", "laranja" };
            BarrasEquipAgr.Definir(_visiveis.GroupBy(e => e.Escola?.Agrupamento?.Nome ?? (e.Escola == null ? "Fora das escolas" : "Sem agrupamento"))
                .Select(g => (PtModerno.TextInfo.ToTitleCase(g.Key.ToLower(PtModerno)), (double)g.Count(), "azul"))
                .OrderByDescending(g => g.Item2).Take(10));
        }
        catch (Exception ex)
        {
            // Os indicadores laterais são informativos: uma falha não pode impedir o módulo de abrir.
            System.Diagnostics.Debug.WriteLine($"Painel lateral: {ex.Message}");
        }
    }
}
