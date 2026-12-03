using LeiriaDISIA.Services.RelatorioAnual;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using static LeiriaDISIA.Services.RelatorioAnual.RelatorioAnualPdf;

namespace LeiriaDISIA.Services.RelatorioPedidos;

/// <summary>
/// Relatório mensal do módulo de Pedidos de Intervenção (A4 retrato), com a identidade visual dos
/// restantes relatórios: capa, fluxo do mês em cascata (com a nota que explica porque pode haver
/// mais pedidos concluídos do que recebidos), tempos de resposta, evolução no ano, origem dos
/// pedidos, pedidos concluídos e pedidos em aberto. Os blocos marcados como «internal» são
/// reutilizados no Relatório Mensal de Atividades.
/// </summary>
public static class RelatorioPedidosPdf
{
    private const string SecApresentacao = "pedidos-apresentacao";
    private const string SecResumo = "pedidos-resumo";
    private const string SecTempos = "pedidos-tempos";
    private const string SecAno = "pedidos-ano";
    private const string SecOrigem = "pedidos-origem";
    private const string SecConcluidos = "pedidos-concluidos";
    private const string SecAbertos = "pedidos-abertos";

    private static readonly string[] Capitulos = { SecResumo, SecTempos, SecAno, SecOrigem, SecConcluidos, SecAbertos };
    private static int Numero(string s) => Array.IndexOf(Capitulos, s) + 1;

    private static readonly string[] Meses =
        { "Janeiro", "Fevereiro", "Março", "Abril", "Maio", "Junho", "Julho", "Agosto", "Setembro", "Outubro", "Novembro", "Dezembro" };
    internal static string NomeMes(int m) => Meses[m - 1];
    internal static string NomeMesMin(int m) => MesesNome[m - 1];
    internal static int MesAnterior(int m) => m == 1 ? 12 : m - 1;

    public static void Gerar(DadosRelatorioPedidos dados, byte[] logoMunicipio, byte[] logoDisia, string caminhoDestino) =>
        Compor(dados, logoMunicipio, logoDisia).GeneratePdf(caminhoDestino);

    public static Document Compor(DadosRelatorioPedidos d, byte[] logoMunicipio, byte[] logoDisia)
    {
        QuestPDF.Settings.License = LicenseType.Community;
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(0);
                page.DefaultTextStyle(x => x.FontFamily("Segoe UI"));
                page.Content().Element(c => ComporCapa(c, d, logoMunicipio));
            });
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.MarginHorizontal(1.7f, Unit.Centimetre);
                page.MarginVertical(1.3f, Unit.Centimetre);
                page.DefaultTextStyle(x => x.FontFamily("Segoe UI").FontSize(9.5f).FontColor(Texto).LineHeight(1.35f));
                page.Header().Element(h => ComporCabecalho(h, d, logoDisia));
                page.Footer().Element(f => ComporRodape(f, d));
                page.Content().Column(col =>
                {
                    ComporApresentacao(col, d);
                    col.Item().PageBreak();
                    ComporResumo(col, d);
                    col.Item().PageBreak();
                    ComporTempos(col, d);
                    ComporAno(col, d);
                    col.Item().PageBreak();
                    ComporOrigem(col, d);
                    col.Item().PageBreak();
                    ComporConcluidos(col, d);
                    col.Item().PageBreak();
                    ComporAbertos(col, d);
                });
            });
        });
    }

    // =========================================================================================
    // Capa, cabeçalho, rodapé, apresentação
    // =========================================================================================

    private static void ComporCapa(IContainer container, DadosRelatorioPedidos d, byte[] logoMunicipio)
    {
        var a4 = PageSizes.A4;
        container.Width(a4.Width).Height(a4.Height).Layers(layers =>
        {
            layers.PrimaryLayer().Svg(size =>
            {
                string F(double v) => GraficosSvg.F(v);
                var w = size.Width; var h = size.Height;
                return $"""
                    <svg xmlns="http://www.w3.org/2000/svg" width="{F(w)}" height="{F(h)}">
                      <defs>
                        <linearGradient id="g" x1="0" y1="0" x2="1" y2="1">
                          <stop offset="0" stop-color="#0B1F33" />
                          <stop offset="0.6" stop-color="{Navy}" />
                          <stop offset="1" stop-color="{Azul}" />
                        </linearGradient>
                      </defs>
                      <rect x="0" y="0" width="{F(w)}" height="{F(h)}" fill="#FFFFFF" />
                      <polygon points="0,0 {F(w)},0 {F(w)},{F(h * 0.56)} 0,{F(h * 0.64)}" fill="url(#g)" />
                      <circle cx="{F(w * 0.86)}" cy="{F(h * 0.12)}" r="{F(w * 0.32)}" fill="#FFFFFF" fill-opacity="0.04" />
                      <polygon points="0,{F(h * 0.64)} {F(w)},{F(h * 0.56)} {F(w)},{F(h * 0.575)} 0,{F(h * 0.655)}" fill="{Laranja}" />
                      <polygon points="0,{F(h * 0.94)} {F(w)},{F(h * 0.90)} {F(w)},{F(h)} 0,{F(h)}" fill="{Navy}" />
                    </svg>
                    """;
            });

            // Cascata do mês, em versão "capa" (sobre fundo escuro)
            layers.Layer().PaddingTop(190).PaddingLeft(300).PaddingRight(40).Height(380).Column(c =>
            {
                c.Item().Text("FLUXO DO MÊS").FontSize(8).Bold().FontColor("#9FD3F0").LetterSpacing(0.12f);
                c.Item().PaddingTop(6).Height(150).Layers(l =>
                {
                    l.PrimaryLayer().Svg(size => GraficosSvg.Cartao(size.Width, size.Height, "#FFFFFF", "#FFFFFF"));
                    l.Layer().Padding(6).Svg(size => GraficosSvg.Cascata(size.Width, size.Height, PassosFluxo(d, curto: true)));
                });
            });

            layers.Layer().PaddingTop(70).PaddingHorizontal(56).Column(col =>
            {
                col.Item().Text("MUNICÍPIO DE LEIRIA  ·  DISIA").FontSize(10).FontColor(Turquesa).Bold().LetterSpacing(0.12f);
                col.Item().PaddingTop(26).Text("Pedidos de").FontSize(30).FontColor("#9FD3F0");
                col.Item().Text("Intervenção").FontSize(36).Bold().FontColor(Colors.White);
                col.Item().PaddingTop(10).Text(NomeMes(d.Mes)).FontSize(30).Bold().FontColor(Laranja);
                col.Item().Text(d.Ano.ToString()).FontSize(30).Bold().FontColor(Colors.White);
                col.Item().PaddingTop(16).Width(220).Text(
                        "Pedidos recebidos e concluídos, tempos de resposta, evolução no ano e pedidos por resolver.")
                    .FontSize(10.5f).FontColor("#C9DCEB").LineHeight(1.4f);
            });

            layers.Layer().PaddingTop(a4.Height * 0.70f).PaddingHorizontal(56).Column(col =>
            {
                col.Item().Row(row =>
                {
                    void NumeroCapa(string valor, string rotulo, string cor)
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text(valor).FontSize(26).Bold().FontColor(cor);
                            c.Item().Text(rotulo).FontSize(8.5f).FontColor(TextoSuave);
                        });
                    }
                    NumeroCapa(N(d.Recebidos), "pedidos recebidos", Azul);
                    NumeroCapa(N(d.ConcluidosNoMes), "pedidos concluídos", Verde);
                    NumeroCapa(N(d.EmAbertoFim), "em aberto no fim do mês", Laranja);
                    NumeroCapa(d.TempoMedioMes != null ? Dias(d.TempoMedioMes.Value) : "—", "tempo médio de conclusão", TurquesaEscuro);
                });
                col.Item().PaddingTop(30).Row(row =>
                {
                    row.ConstantItem(170).Height(44).AlignLeft().AlignMiddle().Image(logoMunicipio).FitArea();
                    row.RelativeItem().PaddingLeft(20).AlignMiddle().Column(c =>
                    {
                        if (!string.IsNullOrWhiteSpace(d.Autor)) c.Item().Text(d.Autor).FontSize(12).Bold().FontColor(Navy);
                        if (!string.IsNullOrWhiteSpace(d.Divisao)) c.Item().Text(d.Divisao).FontSize(9).FontColor(TextoSuave);
                        var contactos = string.Join("  ·  ", new[] { d.Telefone, d.Email }.Where(s => !string.IsNullOrWhiteSpace(s)));
                        if (contactos.Length > 0) c.Item().Text(contactos).FontSize(9).FontColor(TextoSuave);
                    });
                });
            });

            layers.Layer().AlignBottom().PaddingHorizontal(56).PaddingBottom(18).Row(row =>
            {
                row.RelativeItem().Text("Câmara Municipal de Leiria").FontSize(9).FontColor("#C9DCEB");
                row.RelativeItem().AlignRight().Text($"Situação a {d.DataReferencia.ToString("d 'de' MMMM 'de' yyyy", Pt)}")
                    .FontSize(9).FontColor("#C9DCEB");
            });
        });
    }

    private static void ComporCabecalho(IContainer container, DadosRelatorioPedidos d, byte[] logoDisia)
    {
        container.PaddingBottom(10).Column(col =>
        {
            col.Item().Row(row =>
            {
                row.RelativeItem().AlignBottom().Text(t =>
                {
                    t.Span("PEDIDOS DE INTERVENÇÃO ").FontSize(8).Bold().FontColor(Azul).LetterSpacing(0.08f);
                    t.Span($"{NomeMes(d.Mes).ToUpper(Pt)} {d.Ano}").FontSize(8).Bold().FontColor(Laranja).LetterSpacing(0.08f);
                });
                row.AutoItem().AlignBottom().PaddingRight(8).Text("Município de Leiria · DISIA").FontSize(7.5f).FontColor(TextoSuave);
                row.ConstantItem(24).Height(24).Image(logoDisia).FitArea();
            });
            col.Item().PaddingTop(5).Height(1.2f).Background(Contorno);
        });
    }

    private static void ComporRodape(IContainer container, DadosRelatorioPedidos d)
    {
        container.PaddingTop(8).Row(row =>
        {
            var divisao = string.IsNullOrWhiteSpace(d.Divisao) ? "DISIA" : d.Divisao;
            row.RelativeItem().Text($"{divisao} — Câmara Municipal de Leiria  ·  Situação a {d.DataReferencia:dd/MM/yyyy}")
                .FontSize(7).FontColor(TextoSuave);
            row.AutoItem().Text(t =>
            {
                t.DefaultTextStyle(x => x.FontSize(7.5f).FontColor(TextoSuave));
                t.CurrentPageNumber().Bold().FontColor(Azul);
                t.Span(" / ");
                t.TotalPages();
            });
        });
    }

    private static void ComporApresentacao(ColumnDescriptor col, DadosRelatorioPedidos d)
    {
        col.Item().Section(SecApresentacao).PaddingTop(4).Text("Apresentação").FontSize(22).Bold().FontColor(Navy);
        col.Item().PaddingTop(4).PaddingBottom(10).Width(60).Height(3).Background(Turquesa);
        Paragrafo(col,
            $"Este relatório apresenta a atividade do módulo de Pedidos de Intervenção em {NomeMesMin(d.Mes)} de {d.Ano}: os pedidos " +
            "comunicados pelas escolas e jardins de infância, os pedidos concluídos, os tempos de resposta e os pedidos que " +
            "ficaram por resolver no fim do mês. A maior parte dos pedidos chega através da plataforma SIGA, com o respetivo " +
            "número de suporte.");
        Paragrafo(col,
            "Os números são produzidos automaticamente a partir dos registos da aplicação DSM e contam apenas o que aconteceu " +
            $"até {d.DataReferencia.ToString("d 'de' MMMM", Pt)}. Os tempos de conclusão não incluem os períodos em que um " +
            "pedido esteve «em espera» por motivos alheios à DISIA (por exemplo, a aguardar aquisição de equipamento ou um parecer).");
        NotaConcluidos(col, d);

        col.Item().PaddingTop(12).Text("Índice").FontSize(16).Bold().FontColor(Navy);
        col.Item().PaddingTop(8);
        void Item(string titulo, string seccao, string descricao)
        {
            col.Item().SectionLink(seccao).PaddingBottom(7).Row(row =>
            {
                row.ConstantItem(30).Text(Numero(seccao).ToString("00")).FontSize(13).Bold().FontColor(Turquesa);
                row.RelativeItem().Column(c =>
                {
                    c.Item().Text(titulo).FontSize(10.5f).Bold().FontColor(Navy);
                    c.Item().Text(descricao).FontSize(8).FontColor(TextoSuave);
                });
                row.ConstantItem(40).AlignRight().AlignMiddle().Text(t =>
                {
                    t.DefaultTextStyle(x => x.FontSize(9).FontColor(Azul).Bold());
                    t.BeginPageNumberOfSection(seccao);
                });
            });
            col.Item().PaddingBottom(7).Height(0.6f).Background(Contorno);
        }
        Item("Resumo do Mês", SecResumo, "Indicadores, fluxo de pedidos e estado dos pedidos do mês");
        Item("Tempos de Resposta", SecTempos, "Quanto tempo demorou a conclusão dos pedidos");
        Item($"Evolução em {d.Ano}", SecAno, "Pedidos recebidos, concluídos e em aberto mês a mês");
        Item("Origem dos Pedidos", SecOrigem, "Agrupamentos, escolas e plataforma SIGA");
        Item("Pedidos Concluídos no Mês", SecConcluidos, "Lista dos pedidos concluídos, com o tempo de conclusão");
        Item("Pedidos em Aberto", SecAbertos, "Pedidos por resolver no fim do mês");
    }

    // =========================================================================================
    // Blocos partilhados com o Relatório Mensal de Atividades
    // =========================================================================================

    internal static List<(string Rotulo, int Valor, string Cor, bool Total)> PassosFluxo(DadosRelatorioPedidos d, bool curto = false)
    {
        var inicio = new DateTime(d.Ano, d.Mes, 1).AddDays(-1);
        var passos = new List<(string, int, string, bool)>
        {
            (curto ? "Em aberto no início" : $"Em aberto a {inicio:dd/MM}", d.EmAbertoInicio, Navy, true),
            ("Recebidos", d.Recebidos, AzulMedio, false),
            ("Concluídos", -d.ConcluidosNoMes, Verde, false),
        };
        if (d.CanceladosDoMes > 0) passos.Add(("Cancelados", -d.CanceladosDoMes, "#94A3B8", false));
        if (d.AjusteFluxo != 0) passos.Add(("Outros", -d.AjusteFluxo, "#94A3B8", false));
        passos.Add((curto ? "Em aberto no fim" : $"Em aberto a {d.DataReferencia:dd/MM}", d.EmAbertoFim, Laranja, true));
        return passos;
    }

    /// <summary>Nota que explica porque pode haver mais pedidos concluídos do que recebidos no mês.</summary>
    internal static void NotaConcluidos(ColumnDescriptor col, DadosRelatorioPedidos d)
    {
        var texto = "O número de pedidos concluídos num mês pode ser superior ao número de pedidos recebidos nesse mês: " +
                    "conclui-se também pedidos feitos em meses anteriores que ainda estavam por resolver. Os «concluídos no mês» " +
                    "contam-se pela data de conclusão; os «recebidos» pela data do pedido.";
        if (d.ConcluidosDeMesesAnteriores > 0)
            texto += $" Em {NomeMesMin(d.Mes)}, {Plural(d.ConcluidosDeMesesAnteriores, "dos pedidos concluídos tinha", "dos pedidos concluídos tinham")} " +
                     "sido feitos em meses anteriores.";
        Destaque(col, "Nota sobre pedidos concluídos e recebidos", texto, "#B45309", "#FFFBEB", "!");
    }

    internal static string TextoFluxo(DadosRelatorioPedidos d)
    {
        var inicio = new DateTime(d.Ano, d.Mes, 1).AddDays(-1);
        var texto = $"O mês começou com {Plural(d.EmAbertoInicio, "pedido", "pedidos")} em aberto (a {inicio.ToString("d 'de' MMMM", Pt)}). " +
                    $"Entraram {N(d.Recebidos)} e {(d.ConcluidosNoMes == 1 ? "foi concluído 1" : $"foram concluídos {N(d.ConcluidosNoMes)}")}" +
                    (d.CanceladosDoMes > 0 ? $" ({N(d.CanceladosDoMes)} cancelados)" : "") +
                    $", pelo que o mês terminou com {Plural(d.EmAbertoFim, "pedido", "pedidos")} por resolver. ";
        var variacao = d.EmAbertoFim - d.EmAbertoInicio;
        texto += variacao < 0
            ? $"Os pedidos acumulados diminuíram {N(-variacao)} ({Pct(-variacao, Math.Max(1, d.EmAbertoInicio))}): concluiu-se mais do que entrou."
            : variacao > 0
                ? $"Os pedidos acumulados aumentaram {N(variacao)}: entraram mais pedidos do que os que foi possível concluir."
                : "Os pedidos acumulados mantiveram-se.";
        return texto;
    }

    internal static void GraficoFluxo(ColumnDescriptor col, DadosRelatorioPedidos d, string legenda)
    {
        col.Item().ShowEntire().Column(bloco =>
        {
            Subtitulo(bloco, "Fluxo de pedidos no mês");
            bloco.Item().Height(165).Svg(size => GraficosSvg.Cascata(size.Width, size.Height, PassosFluxo(d)));
            Legenda(bloco, legenda);
        });
        Paragrafo(col, TextoFluxo(d));
    }

    internal static void TabelaEmAberto(ColumnDescriptor col, IReadOnlyList<PedidoLinha> lista, bool comMotivo = true, bool cabecalho = true, int inicio = 0)
    {
        col.Item().Table(t =>
        {
            t.ColumnsDefinition(c =>
            {
                c.ConstantColumn(48);
                c.RelativeColumn(2.4f);
                c.RelativeColumn(4.2f);
                c.ConstantColumn(62);
                c.ConstantColumn(34);
            });
            if (cabecalho)
            t.Header(h =>
            {
                foreach (var (cab, centro) in new[] { ("Pedido", false), ("Escola", false), ("Razão", false), ("Estado", true), ("Dias", true) })
                {
                    var cel = h.Cell().Element(CelulaCabecalho);
                    (centro ? cel.AlignCenter() : cel).Text(cab).FontSize(7.2f).Bold().FontColor(Colors.White);
                }
            });
            for (var i = 0; i < lista.Count; i++)
            {
                var p = lista[i];
                var n = inicio + i;
                t.Cell().Element(c => CelulaDados(c, n)).Text(p.DataPedido.ToString("dd/MM/yy")).FontSize(7.2f).FontColor(TextoSuave);
                t.Cell().Element(c => CelulaDados(c, n)).Column(c =>
                {
                    c.Item().Text(p.Escola).FontSize(7.5f).Bold().FontColor(Navy).LineHeight(1.15f);
                    var sub = string.Join(" · ", new[] { p.Agrupamento, p.NumeroSiga.Length > 0 ? $"SIGA {p.NumeroSiga}" : null }.Where(s => !string.IsNullOrEmpty(s) && s != "—"));
                    if (sub.Length > 0) c.Item().Text(sub).FontSize(6.5f).FontColor(TextoSuave);
                });
                t.Cell().Element(c => CelulaDados(c, n)).Column(c =>
                {
                    c.Item().Text(p.Razao).FontSize(7.2f).LineHeight(1.2f);
                    if (comMotivo && p.Motivo.Length > 0)
                        c.Item().PaddingTop(1).Text($"Motivo: {p.Motivo}").FontSize(6.8f).Italic().FontColor("#B45309");
                });
                t.Cell().Element(c => CelulaDados(c, n)).AlignCenter().AlignMiddle()
                    .Text(p.Estado).FontSize(7).Bold().FontColor(p.CorEstado);
                t.Cell().Element(c => CelulaDados(c, n)).AlignCenter().Text(N(p.Dias)).FontSize(8).Bold()
                    .FontColor(p.Dias > 21 ? Vermelho : p.Dias > 7 ? Laranja : Texto);
            }
        });
    }

    // =========================================================================================
    // 01 — Resumo do mês
    // =========================================================================================

    private static void ComporResumo(ColumnDescriptor col, DadosRelatorioPedidos d)
    {
        AberturaCapitulo(col, SecResumo, Numero(SecResumo), "Resumo do Mês",
            $"Os indicadores essenciais de {NomeMesMin(d.Mes)} de {d.Ano}: quantos pedidos entraram, quantos se concluíram e " +
            "quantos ficaram por resolver.");

        Kpis(col,
            (N(d.Recebidos), "Pedidos recebidos", Variacao(d.Recebidos, d.RecebidosMesAnterior, $"{NomeMesMin(MesAnterior(d.Mes))}"), Azul),
            (N(d.ConcluidosNoMes), "Pedidos concluídos", d.ConcluidosDeMesesAnteriores > 0 ? $"{N(d.ConcluidosDeMesesAnteriores)} de meses anteriores" : "todos feitos neste mês", Verde),
            (N(d.DoMesEmAberto), "Do mês ainda em aberto", $"{N(d.DoMesConcluidos)} dos {N(d.Recebidos)} já concluídos", Laranja),
            (N(d.EmAbertoFim), "Em aberto no fim do mês", $"{N(d.EmAbertoInicio)} no início do mês", d.EmAbertoFim > d.EmAbertoInicio ? Vermelho : Navy));
        Kpis(col,
            (d.TempoMedioMes != null ? Dias(d.TempoMedioMes.Value) : "—", $"Tempo médio — {NomeMesMin(d.Mes)}", "pedidos feitos no mês e concluídos", TurquesaEscuro),
            (d.TempoMedioMesAnterior != null ? Dias(d.TempoMedioMesAnterior.Value) : "—", $"Tempo médio — {NomeMesMin(MesAnterior(d.Mes))}", "pedidos feitos no mês anterior", "#64748B"),
            (d.TempoMedioAno != null ? Dias(d.TempoMedioAno.Value) : "—", $"Tempo médio — {d.Ano}", $"concluídos até {NomeMesMin(d.Mes)}", AzulMedio),
            (d.ConcluidosNoMes > 0 ? $"{N(d.PctAte7Dias)}%" : "—", "Concluídos até 7 dias", "dos concluídos no mês", Verde));

        GraficoFluxo(col, d, "Figura 1 — Pedidos em aberto no início do mês, recebidos, concluídos e em aberto no fim do mês.");

        col.Item().ShowEntire().Row(row =>
        {
            row.RelativeItem(1.5f).Element(c => Painel(c, $"Estado atual dos pedidos feitos em {NomeMesMin(d.Mes)}", p =>
            {
                if (d.EstadoPedidosDoMes.Count == 0)
                    p.Item().Height(110).AlignCenter().AlignMiddle().Text("Sem pedidos neste mês.").FontSize(8).Italic().FontColor(TextoSuave);
                else
                    p.Item().Height(110).Svg(size => GraficosSvg.Donut(size.Width, size.Height,
                        d.EstadoPedidosDoMes.Select(x => (x.Nome, x.Valor, x.CorHex)).ToList(), N(d.Recebidos), "pedidos"));
            }));
            row.ConstantItem(10);
            row.RelativeItem().Element(c => Painel(c, "Recebidos pela plataforma SIGA", p =>
            {
                var pct = d.Recebidos == 0 ? 0 : 100.0 * d.ComNumeroSiga / d.Recebidos;
                p.Item().AlignCenter().Width(84).Height(84).Svg(size => GraficosSvg.AnelProgresso(size.Width, pct, Turquesa, "com nº SIGA"));
                p.Item().PaddingTop(4).AlignCenter().Text($"{N(d.ComNumeroSiga)} de {N(d.Recebidos)} pedidos").FontSize(7.5f).FontColor(TextoSuave);
            }));
        });
        Legenda(col, "Figura 2 — Estado atual dos pedidos do mês e pedidos com número de suporte da plataforma SIGA.");
    }

    private static string Variacao(int atual, int anterior, string nomeAnterior)
    {
        if (anterior == 0) return $"sem pedidos em {nomeAnterior}";
        var pct = 100.0 * (atual - anterior) / anterior;
        return Math.Abs(pct) < 0.5 ? $"igual a {nomeAnterior}" : $"{(pct > 0 ? "+" : "−")}{N(Math.Abs(pct))}% face a {nomeAnterior}";
    }

    // =========================================================================================
    // 02 — Tempos
    // =========================================================================================

    private static void ComporTempos(ColumnDescriptor col, DadosRelatorioPedidos d)
    {
        AberturaCapitulo(col, SecTempos, Numero(SecTempos), "Tempos de Resposta",
            "Quanto tempo demorou, desde o pedido até à conclusão, cada pedido concluído no mês — sem contar o tempo em que " +
            "esteve «em espera».");

        if (d.DistribuicaoTempos.Sum(x => x.Valor) == 0)
        {
            SemRegistos(col, "Não houve pedidos concluídos neste mês.");
            return;
        }

        col.Item().ShowEntire().Row(row =>
        {
            row.RelativeItem(1.7f).Element(c => Painel(c, $"Tempo de conclusão dos {N(d.ConcluidosNoMes)} pedidos concluídos", p =>
                p.Item().Height(GraficosSvg.AlturaBarrasHorizontais(d.DistribuicaoTempos.Count, 20)).Svg(size =>
                    GraficosSvg.BarrasHorizontais(size.Width, d.DistribuicaoTempos.Select(x => (x.Nome, x.Valor)).ToList(), Verde,
                        new[] { "#15803D", Verde, "#4ADE80", Laranja, "#F97316", Vermelho }, larguraRotulo: 86, alturaLinha: 20))));
            row.ConstantItem(10);
            row.RelativeItem().Element(c => Painel(c, "Concluídos até 7 dias", p =>
            {
                p.Item().AlignCenter().Width(90).Height(90).Svg(size => GraficosSvg.AnelProgresso(size.Width, d.PctAte7Dias, Verde, "até 7 dias"));
                if (d.TempoMedianoConcluidosNoMes != null)
                    p.Item().PaddingTop(4).AlignCenter().Text($"mediana: {Dias(d.TempoMedianoConcluidosNoMes.Value)}").FontSize(8).Bold().FontColor(Navy);
            }));
        });
        Legenda(col, "Figura 3 — Distribuição dos tempos de conclusão dos pedidos concluídos no mês.");

        var frases = new List<string>();
        if (d.TempoMedioConcluidosNoMes != null && d.TempoMedianoConcluidosNoMes != null)
            frases.Add($"Os pedidos concluídos em {NomeMesMin(d.Mes)} demoraram, em média, {Dias(d.TempoMedioConcluidosNoMes.Value)} " +
                       $"(mediana de {Dias(d.TempoMedianoConcluidosNoMes.Value)}); {N(d.PctAte7Dias)}% ficaram resolvidos em até uma semana.");
        if (d.ConcluidosDeMesesAnteriores > 0)
            frases.Add($"Como {Plural(d.ConcluidosDeMesesAnteriores, "destes pedidos tinha sido feito", "destes pedidos tinham sido feitos")} em meses " +
                       "anteriores, os tempos mais longos refletem sobretudo a resolução de pedidos acumulados.");
        if (d.TempoMedioMes != null)
        {
            var t = $"Considerando só os pedidos feitos em {NomeMesMin(d.Mes)} e já concluídos, o tempo médio foi de {Dias(d.TempoMedioMes.Value)}";
            if (d.TempoMedioMesAnterior != null)
                t += d.TempoMedioMes < d.TempoMedioMesAnterior
                    ? $", abaixo dos {Dias(d.TempoMedioMesAnterior.Value)} de {NomeMesMin(MesAnterior(d.Mes))}"
                    : $", contra {Dias(d.TempoMedioMesAnterior.Value)} em {NomeMesMin(MesAnterior(d.Mes))}";
            frases.Add(t + ".");
        }
        Paragrafo(col, string.Join(" ", frases));
    }

    // =========================================================================================
    // 03 — Evolução no ano
    // =========================================================================================

    private static void ComporAno(ColumnDescriptor col, DadosRelatorioPedidos d)
    {
        col.Item().Height(10);
        col.Item().ShowEntire().Column(bloco =>
        {
            AberturaCapitulo(bloco, SecAno, Numero(SecAno), $"Evolução em {d.Ano}",
                "Pedidos recebidos e concluídos em cada mês, e pedidos que ficaram por resolver no fim de cada mês.");
            var meses = Enumerable.Range(0, d.Mes).ToList();
            bloco.Item().Height(150).Svg(size => GraficosSvg.ColunasDuplas(size.Width, size.Height,
                meses.Select(m => MesesCurto[m]).ToList(),
                meses.Select(m => d.RecebidosPorMes[m]).ToList(), "Recebidos", AzulMedio,
                meses.Select(m => d.ConcluidosPorMes[m]).ToList(), "Concluídos", Verde));
            Legenda(bloco, "Figura 4 — Pedidos recebidos e concluídos em cada mês.");
        });

        var mesesComDados = Enumerable.Range(0, d.Mes).Where(m => d.RecebidosPorMes[m] + d.ConcluidosPorMes[m] + d.EmAbertoFimPorMes[m] > 0).ToList();
        if (mesesComDados.Count > 0)
        {
            var primeiro = mesesComDados.First();
            var meses = Enumerable.Range(primeiro, d.Mes - primeiro).ToList();
            col.Item().ShowEntire().Row(row =>
            {
                row.RelativeItem().Element(c => Painel(c, "Em aberto no fim de cada mês", p =>
                    p.Item().Height(120).Svg(size => GraficosSvg.Colunas(size.Width, size.Height, meses.Select(m => MesesCurto[m]).ToList(),
                        meses.Select(m => d.EmAbertoFimPorMes[m]).ToList(), Laranja, "#B45309", mostrarMedia: false, indiceDestaque: meses.Count - 1))));
                row.ConstantItem(10);
                row.RelativeItem().Element(c => Painel(c, "Tempo médio de conclusão por mês", p =>
                    p.Item().Height(120).Svg(size => GraficosSvg.LinhaValores(size.Width, size.Height, meses.Select(m => MesesCurto[m]).ToList(),
                        meses.Select(m => d.TempoMedioPorMes[m]).ToList(), TurquesaEscuro, " d"))));
            });
            Legenda(col, "Figura 5 — Pedidos por resolver no fim de cada mês e tempo médio de conclusão dos pedidos concluídos em cada mês (dias).");
        }

        var maxAbertos = d.EmAbertoFimPorMes.Take(d.Mes).Max();
        var mesMax = Array.IndexOf(d.EmAbertoFimPorMes, maxAbertos) + 1;
        Paragrafo(col,
            $"Em {d.Ano} foram recebidos {N(d.RecebidosAno)} pedidos e concluídos {N(d.ConcluidosAno)}. " +
            (maxAbertos > 0
                ? $"O maior número de pedidos por resolver registou-se no fim de {NomeMesMin(mesMax)} ({N(maxAbertos)}); " +
                  $"no fim de {NomeMesMin(d.Mes)} eram {N(d.EmAbertoFim)}."
                : ""));
    }

    // =========================================================================================
    // 04 — Origem
    // =========================================================================================

    private static void ComporOrigem(ColumnDescriptor col, DadosRelatorioPedidos d)
    {
        AberturaCapitulo(col, SecOrigem, Numero(SecOrigem), "Origem dos Pedidos",
            $"De onde vieram os {Plural(d.Recebidos, "pedido recebido", "pedidos recebidos")} em {NomeMesMin(d.Mes)} e por que canal chegaram.");

        if (d.Recebidos == 0)
        {
            SemRegistos(col, "Não foram recebidos pedidos neste mês.");
            return;
        }

        col.Item().ShowEntire().Column(bloco =>
        {
            Subtitulo(bloco, "Pedidos por agrupamento");
            bloco.Item().Height(GraficosSvg.AlturaBarrasHorizontais(d.PorAgrupamento.Count, 21)).Svg(size =>
                GraficosSvg.BarrasHorizontais(size.Width, d.PorAgrupamento.Select(x => (x.Nome, x.Valor)).ToList(), AzulMedio,
                    d.PorAgrupamento.Select((x, i) => i == 0 ? Navy : AzulMedio).ToList(), larguraRotulo: 90, alturaLinha: 21));
            Legenda(bloco, "Figura 6 — Pedidos recebidos no mês por agrupamento de escolas.");
        });

        var pctSiga = 100.0 * d.ComNumeroSiga / d.Recebidos;
        var texto = $"O agrupamento {d.PorAgrupamento[0].Nome} foi o que fez mais pedidos ({N(d.PorAgrupamento[0].Valor)}). " +
                    $"{N(d.ComNumeroSiga)} dos {N(d.Recebidos)} pedidos ({N(pctSiga)}%) chegaram pela plataforma SIGA, com número de suporte; " +
                    $"no conjunto do ano, a proporção é de {Pct(d.ComNumeroSigaAno, Math.Max(1, d.RecebidosAno))}.";
        Paragrafo(col, texto);

        if (d.EscolasComMaisPedidos.Count > 0)
            col.Item().ShowEntire().Column(bloco =>
            {
                Subtitulo(bloco, "Escolas com mais pedidos no mês");
                bloco.Item().Height(GraficosSvg.AlturaBarrasHorizontais(d.EscolasComMaisPedidos.Count, 20)).Svg(size =>
                    GraficosSvg.BarrasHorizontais(size.Width, d.EscolasComMaisPedidos.Select(x => (x.Nome, x.Valor)).ToList(), Turquesa,
                        larguraRotulo: 220, alturaLinha: 20, mostrarPercentagem: false));
                Legenda(bloco, "Figura 7 — Escolas com dois ou mais pedidos no mês.");
            });
    }

    // =========================================================================================
    // 05 — Concluídos
    // =========================================================================================

    private static void ComporConcluidos(ColumnDescriptor col, DadosRelatorioPedidos d)
    {
        AberturaCapitulo(col, SecConcluidos, Numero(SecConcluidos), "Pedidos Concluídos no Mês",
            $"Os {Plural(d.ConcluidosNoMes, "pedido concluído", "pedidos concluídos")} em {NomeMesMin(d.Mes)}, por data de conclusão. " +
            "Os pedidos assinalados como «mês ant.» foram feitos em meses anteriores.");

        if (d.Concluidos.Count == 0)
        {
            SemRegistos(col, "Nenhum pedido concluído neste mês.");
            return;
        }

        col.Item().Table(t =>
        {
            t.ColumnsDefinition(c =>
            {
                c.ConstantColumn(50);
                c.ConstantColumn(40);
                c.RelativeColumn(2.3f);
                c.RelativeColumn(4f);
                c.ConstantColumn(30);
                c.ConstantColumn(34);
            });
            t.Header(h =>
            {
                foreach (var (cab, centro) in new[] { ("Pedido", false), ("Concl.", false), ("Escola", false), ("Razão", false), ("Dias", true), ("Espera", true) })
                {
                    var cel = h.Cell().Element(CelulaCabecalho);
                    (centro ? cel.AlignCenter() : cel).Text(cab).FontSize(7.2f).Bold().FontColor(Colors.White);
                }
            });
            for (var i = 0; i < d.Concluidos.Count; i++)
            {
                var p = d.Concluidos[i];
                var n = i;
                t.Cell().Element(c => CelulaDados(c, n)).Column(c =>
                {
                    c.Item().Text(p.DataPedido.ToString("dd/MM/yy")).FontSize(7.2f).FontColor(TextoSuave);
                    if (p.DeMesAnterior)
                        c.Item().PaddingTop(1).Background("#FEF3C7").PaddingHorizontal(2).Text("mês ant.").FontSize(6).Bold().FontColor("#B45309");
                });
                t.Cell().Element(c => CelulaDados(c, n)).Text(p.DataConclusao?.ToString("dd/MM") ?? "—").FontSize(7.2f).Bold().FontColor(Verde);
                t.Cell().Element(c => CelulaDados(c, n)).Column(c =>
                {
                    c.Item().Text(p.Escola).FontSize(7.4f).Bold().FontColor(Navy).LineHeight(1.15f);
                    var sub = string.Join(" · ", new[] { p.Agrupamento, p.NumeroSiga.Length > 0 ? $"SIGA {p.NumeroSiga}" : null }.Where(s => !string.IsNullOrEmpty(s) && s != "—"));
                    if (sub.Length > 0) c.Item().Text(sub).FontSize(6.5f).FontColor(TextoSuave);
                });
                t.Cell().Element(c => CelulaDados(c, n)).Text(p.Razao).FontSize(7.1f).LineHeight(1.2f);
                t.Cell().Element(c => CelulaDados(c, n)).AlignCenter().Text(N(p.Dias)).FontSize(8).Bold()
                    .FontColor(p.Dias <= 7 ? Verde : p.Dias <= 21 ? Laranja : Vermelho);
                t.Cell().Element(c => CelulaDados(c, n)).AlignCenter().Text(p.DiasEspera > 0 ? N(p.DiasEspera) : "—").FontSize(7.2f).FontColor(TextoSuave);
            }
        });
        Legenda(col, "Tabela 1 — Pedidos concluídos no mês. Dias: até à conclusão, sem o tempo em espera (verde até 7, laranja até 21, " +
                     "vermelho acima de 21). Espera: dias em que o pedido esteve «em espera».");
    }

    // =========================================================================================
    // 06 — Em aberto
    // =========================================================================================

    private static void ComporAbertos(ColumnDescriptor col, DadosRelatorioPedidos d)
    {
        AberturaCapitulo(col, SecAbertos, Numero(SecAbertos), "Pedidos em Aberto",
            $"Os pedidos que estavam por resolver a {d.DataReferencia.ToString("d 'de' MMMM", Pt)}, de qualquer mês, " +
            "com o estado e há quantos dias aguardam.");

        if (d.EmAberto.Count == 0)
        {
            Destaque(col, "Sem pedidos em aberto", "Todos os pedidos estavam resolvidos no fim do mês.", Verde, "#F0FDF4", "●");
            return;
        }

        col.Item().ShowEntire().Row(row =>
        {
            row.RelativeItem().Element(c => Painel(c, "Por estado", p =>
                p.Item().Height(96).Svg(size => GraficosSvg.Donut(size.Width, size.Height,
                    d.EmAbertoPorEstado.Select(x => (x.Nome, x.Valor, x.CorHex)).ToList(), N(d.EmAbertoFim), "em aberto"))));
            row.ConstantItem(10);
            row.RelativeItem().Element(c => Painel(c, "Há quanto tempo aguardam", p =>
                p.Item().Height(GraficosSvg.AlturaBarrasHorizontais(d.EmAbertoPorIdade.Count, 21)).Svg(size =>
                    GraficosSvg.BarrasHorizontais(size.Width, d.EmAbertoPorIdade.Select(x => (x.Nome, x.Valor)).ToList(), Laranja,
                        new[] { Verde, Laranja, "#F97316", Vermelho }, larguraRotulo: 74, alturaLinha: 21))));
        });
        Legenda(col, "Figura 8 — Pedidos em aberto no fim do mês, por estado e por tempo de espera.");

        var antigos = d.EmAberto.Count(p => p.Dias > 21);
        var emEspera = d.EmAberto.Count(p => p.Estado == "Em espera");
        Paragrafo(col,
            $"No fim do mês {(d.EmAbertoFim == 1 ? "ficou 1 pedido" : $"ficaram {N(d.EmAbertoFim)} pedidos")} por resolver" +
            (antigos > 0 ? $", {N(antigos)} dos quais há mais de três semanas" : "") + ". " +
            (emEspera > 0
                ? $"{Plural(emEspera, "está «em espera»", "estão «em espera»")} por motivos alheios à DISIA (indicados na tabela), " +
                  "pelo que esse tempo não conta para os tempos de conclusão."
                : ""));

        TabelaEmAberto(col, d.EmAberto);
        Legenda(col, "Tabela 2 — Pedidos em aberto no fim do mês. Dias: desde a data do pedido (laranja acima de 7, vermelho acima de 21).");

        Lista(col, new[]
        {
            "Fonte: módulo Pedidos de Intervenção da aplicação DSM, à data de emissão do relatório.",
            "Recebidos: pela data do pedido. Concluídos: pela data de conclusão, qualquer que seja a data do pedido.",
            "Em aberto numa data: pedidos já feitos nessa data e ainda não concluídos (os cancelados não contam).",
            "Tempos de conclusão: dias entre o pedido e a conclusão, sem contar o tempo «em espera».",
            "Tempo médio do mês: pedidos feitos no mês e já concluídos (a mesma regra dos cartões do módulo Pedidos)."
        }, TextoSuave, "Notas metodológicas");
    }
}
