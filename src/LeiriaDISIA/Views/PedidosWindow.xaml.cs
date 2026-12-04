using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using LeiriaDISIA.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Win32;

namespace LeiriaDISIA.Views;

public partial class PedidosWindow : Window
{
    private List<PedidoIntervencao> _todos = new();

    /// <summary>Lista atualmente visível na grelha (já com a pesquisa aplicada) — usada pelo
    /// "Relatório do Módulo" para o relatório refletir exatamente o que está a ser visto.</summary>
    private List<PedidoIntervencao> _visiveis = new();

    public PedidosWindow()
    {
        InitializeComponent();
        // Perfil Guest (Services/SessaoAtual.PodeEditar): acesso só de leitura a este módulo -
        // ver Services/PermissoesService.cs.
        LeiriaDISIA.Services.PermissoesService.AplicarSomenteLeituraSeGuest(BtnInserir);

        // (7.1) Legenda dos quadrados de cor da coluna "Estado"
        LegendaEstados.ItemsSource = Enum.GetValues<EstadoPedido>()
            .Select(estado =>
            {
                var nomeExibicao = App.Db.EstadosCorPersonalizados
                    .FirstOrDefault(e => e.Grupo == GruposEstadoCor.Pedido && e.NomeEstado == estado.ToString())
                    ?.NomeExibicao;
                return new { Nome = string.IsNullOrWhiteSpace(nomeExibicao) ? estado.ToString() : nomeExibicao, Cor = EstadoCores.CorEstadoPedido(estado) };
            })
            .ToList();

        Recarregar();
    }

    private void MenuPrincipal_Click(object sender, RoutedEventArgs e) => Close();

    private void Filtro_TextChanged(object sender, TextChangedEventArgs e) => AplicarFiltro();

    private void Recarregar()
    {
        _todos = App.Db.PedidosIntervencao
            .Include(p => p.Escola)
            .Include(p => p.Agrupamento)
            .OrderByDescending(p => p.DataPedido)
            .ToList();
        AtualizarCartoesResumo();
        AtualizarPainelModerno();
        AplicarFiltro();
    }

    /// <summary>Cartões de resumo do módulo (ver Views/PedidosWindow.xaml) — sempre calculados
    /// sobre TODOS os pedidos (<see cref="_todos"/>), não sobre a lista filtrada/pesquisada visível
    /// na grelha, já que são estatísticas do módulo como um todo. As médias de tempo usam
    /// <see cref="PedidoIntervencao.DiasParaConclusaoExcluindoEspera"/> — que já exclui o tempo
    /// passado "Em Espera" (ver Models/PedidoIntervencao.cs) — e só entram pedidos concluídos DEPOIS
    /// de este rastreio ter sido adicionado; pedidos antigos, já concluídos antes disso, continuam a
    /// contar para a média (não há forma de saber retroativamente quanto tempo estiveram "Em
    /// Espera"), mas o próprio "vamos começar a contabilizar isto agora" já foi assumido ao pedir
    /// esta funcionalidade.
    ///
    /// "Ano" e "Mês" agrupam por datas DIFERENTES, de propósito — "Ano" agrupa pela data de
    /// CONCLUSÃO (todos os pedidos fechados este ano, venham de quando vierem), mas "Mês" agrupa
    /// pela data do PEDIDO (só pedidos feitos este mês) — um pedido feito em julho e só concluído
    /// agora em setembro conta para a média anual (correto, mostra o tempo real que levou), mas NÃO
    /// para a média mensal, que ficaria "contaminada" pela sua duração toda mesmo só tendo sido
    /// concluído por coincidência este mês.</summary>
    private void AtualizarCartoesResumo()
    {
        TxtCardEmAberto.Text = _todos.Count(p => p.EstaEmAberto).ToString();
        // "Em Espera" fica de fora aqui de propósito — um pedido "Em Espera" há muito tempo não é
        // um pedido que a DISIA esteja a deixar por fazer, é um pedido parado à espera de algo
        // (ex.: aquisição de material) que não depende da DISIA; contá-lo como "urgente" ao lado de
        // pedidos genuinamente parados por fazer (Pendente/Em Andamento) distorcia o indicador.
        TxtCardUrgentes.Text = _todos.Count(p =>
            (p.Estado is EstadoPedido.Pendente or EstadoPedido.EmAndamento) && p.DiasEmAberto > 21).ToString();

        var hoje = DateTime.Today;

        var concluidosEsteAno = _todos.Where(p => p.Estado == EstadoPedido.Concluido && p.DataConclusao?.Year == hoje.Year).ToList();
        TxtCardConcluidosAno.Text = concluidosEsteAno.Count.ToString();
        TxtCardMediaAno.Text = FormatarMediaDias(concluidosEsteAno);

        var pedidosDesteMes = _todos.Where(p =>
            p.Estado == EstadoPedido.Concluido && p.DataPedido.Year == hoje.Year && p.DataPedido.Month == hoje.Month).ToList();
        TxtCardMediaMes.Text = FormatarMediaDias(pedidosDesteMes);

        // Nome do mês nos rótulos, e uma explicação quando o cartão do mês ainda não tem dados: no
        // início do mês (ou num mês calmo) é normal não haver pedidos FEITOS este mês já concluídos,
        // e o "—" sozinho parecia um erro.
        var cultura = new System.Globalization.CultureInfo("pt-PT");
        string NomeMes(DateTime d) { var n = d.ToString("MMMM", cultura); return char.ToUpper(n[0]) + n[1..]; }
        TxtCardMediaMes.Rotulo = $"tempo médio de conclusão ({NomeMes(hoje)})";
        TxtCardMediaMesAnterior.Rotulo = $"tempo médio de conclusão ({NomeMes(hoje.AddMonths(-1))})";
        if (pedidosDesteMes.Count == 0)
        {
            var feitosEsteMes = _todos.Count(p => p.DataPedido.Year == hoje.Year && p.DataPedido.Month == hoje.Month);
            TxtCardMediaMes.Detalhe = feitosEsteMes == 0
                ? $"Ainda não há pedidos feitos em {NomeMes(hoje).ToLower(cultura)}."
                : $"{feitosEsteMes} pedido(s) deste mês, nenhum concluído ainda.";
            TxtCardMediaMes.DetalheVisibility = Visibility.Visible;
        }
        else
        {
            TxtCardMediaMes.DetalheVisibility = Visibility.Collapsed;
        }

        // Cartão de comparação (a pedido) — mesmo cálculo do mês corrente (agrupa por DATA DO
        // PEDIDO, não de conclusão — ver comentário acima), mas para o mês imediatamente anterior.
        var mesAnterior = hoje.AddMonths(-1);
        var pedidosMesAnterior = _todos.Where(p =>
            p.Estado == EstadoPedido.Concluido && p.DataPedido.Year == mesAnterior.Year && p.DataPedido.Month == mesAnterior.Month);
        TxtCardMediaMesAnterior.Text = FormatarMediaDias(pedidosMesAnterior);
    }

    /// <summary>"—" sem nenhum pedido concluído no período (nada para fazer média), senão a média
    /// arredondada a uma casa decimal, em dias.</summary>
    private static string FormatarMediaDias(IEnumerable<PedidoIntervencao> pedidos)
    {
        var dias = pedidos.Select(p => p.DiasParaConclusaoExcluindoEspera).Where(d => d != null).Select(d => d!.Value).ToList();
        return dias.Count == 0 ? "—" : $"{dias.Average():0.#} dias";
    }

    private void AplicarFiltro()
    {
        IEnumerable<PedidoIntervencao> resultado = _todos;

        // Por omissão, só mostra os pedidos que ainda precisam de atenção (EstaEmAberto: Pendente,
        // Em Andamento, Em Espera) — os já Concluídos/Cancelados deixam de aparecer assim que
        // mudam para esse estado, para não se acumularem na lista e dificultarem ver o que
        // realmente falta resolver. O checkbox "Mostrar concluídos/cancelados" reverte isto,
        // mostrando tudo (mesmo critério "EstaEmAberto" já usado noutros sítios da aplicação,
        // ex.: contagem "Em Aberto" nos relatórios de Pedidos).
        if (ChkMostrarConcluidos?.IsChecked != true)
            resultado = resultado.Where(p => p.EstaEmAberto);

        var termo = TxtPesquisa?.Text?.Trim();
        if (!string.IsNullOrWhiteSpace(termo))
        {
            resultado = resultado.Where(p =>
                (p.Escola != null && p.Escola.Nome.Contains(termo, StringComparison.OrdinalIgnoreCase)) ||
                (p.Agrupamento != null && p.Agrupamento.Nome.Contains(termo, StringComparison.OrdinalIgnoreCase)) ||
                (p.Razao != null && p.Razao.Contains(termo, StringComparison.OrdinalIgnoreCase)));
        }

        Grid.ItemsSource = _visiveis = resultado.ToList();
    }

    private void ChkMostrarConcluidos_Changed(object sender, RoutedEventArgs e) => AplicarFiltro();

    private void Inserir_Click(object sender, RoutedEventArgs e)
    {
        var janela = new PedidoEditWindow(null) { Owner = this };
        janela.ShowDialog();
        if (janela.Sucesso) Recarregar();
    }

    private void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (Grid.SelectedItem is not PedidoIntervencao pedido) return;

        var janela = new PedidoEditWindow(pedido) { Owner = this };
        janela.ShowDialog();
        if (janela.Sucesso) Recarregar();
    }

    private void PlanearRota_Click(object sender, RoutedEventArgs e)
    {
        var janela = new PlanearRotaWindow { Owner = this };
        janela.ShowDialog();
        Recarregar();
    }

    private void Relatorio_Click(object sender, RoutedEventArgs e)
    {
        // (1.1) O relatório do módulo reflete exatamente o que está a ser visto na grelha (pesquisa
        // aplicada), em vez da lista completa de pedidos.
        if (_visiveis.Count == 0)
        {
            MessageBox.Show("Não existem pedidos a corresponder ao filtro atual para incluir no relatório.",
                "Sem dados para o relatório", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "Guardar guia de visitas (pedidos de intervenção)",
            Filter = "Ficheiro PDF (*.pdf)|*.pdf",
            FileName = $"Guia_Visitas_Pedidos_{DateTime.Today:yyyyMMdd}.pdf"
        };
        if (dialog.ShowDialog() != true) return;

        try
        {
            var servico = new LeiriaDISIA.Services.RelatorioService(App.Db);
            // v16.19: o relatório do módulo passou a ser o Guia de Visitas (pedidos visíveis, agrupados
            // por escola, pela ordem da grelha). A lista simples continua em Relatórios → Lista de Pedidos.
            servico.GerarGuiaVisitasPedidos(dialog.FileName, _visiveis.Select(p => p.Id).ToList());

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
            var estados = new (string Nome, EstadoPedido Estado, string Cor)[]
            {
                ("Pendente", EstadoPedido.Pendente, "ambar"), ("Em andamento", EstadoPedido.EmAndamento, "azul"),
                ("Em espera", EstadoPedido.EmEspera, "roxo"), ("Concluído", EstadoPedido.Concluido, "verde"), ("Cancelado", EstadoPedido.Cancelado, "cinza")
            };
            BarrasPedidosEstado.Definir(estados.Select(e => (e.Nome, (double)_todos.Count(p => p.Estado == e.Estado), e.Cor)));
            var abertos = _todos.Where(p => p.EstaEmAberto).ToList();
            BarrasPedidosTempo.Definir(new[]
            {
                ("Até 7 dias", (double)abertos.Count(p => p.DiasEmAberto <= 7), "verde"),
                ("8 a 21 dias", (double)abertos.Count(p => p.DiasEmAberto is > 7 and <= 21), "ambar"),
                ("Mais de 21 dias", (double)abertos.Count(p => p.DiasEmAberto > 21), "vermelho")
            });
            BarrasPedidosAgr.Definir(abertos
                .GroupBy(p => p.Agrupamento?.Nome ?? p.Escola?.Agrupamento?.Nome ?? "Sem agrupamento")
                .Select(g => (PtModerno.TextInfo.ToTitleCase(g.Key.ToLower(PtModerno)), (double)g.Count(), "azul"))
                .OrderByDescending(g => g.Item2).Take(8));
        }
        catch (Exception ex)
        {
            // Os indicadores laterais são informativos: uma falha não pode impedir o módulo de abrir.
            System.Diagnostics.Debug.WriteLine($"Painel lateral: {ex.Message}");
        }
    }
}
