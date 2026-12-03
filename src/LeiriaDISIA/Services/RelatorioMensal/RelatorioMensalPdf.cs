using System.Globalization;
using LeiriaDISIA.Services.RelatorioAnual;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using static LeiriaDISIA.Services.RelatorioAnual.RelatorioAnualPdf;

namespace LeiriaDISIA.Services.RelatorioMensal;

/// <summary>
/// Relatório Mensal de Atividades em PDF (A4 retrato), com a mesma identidade visual do Relatório
/// Anual: capa com o mapa do concelho, índice com páginas reais, "o mês em números" (com
/// comparação com o mês anterior e calendário do mês), intervenções nas escolas (com mapa por
/// freguesia), pedidos, equipamento, plataforma SIGA, atividades da DISIA, acumulado do ano (em
/// dezembro, a retrospetiva completa do ano), reflexão crítica e, se disponível, o Dashboard em anexo.
///
/// Desenha apenas a partir de <see cref="DadosRelatorioMensal"/> (ver <see cref="RelatorioMensalColetor"/>).
/// Todos os textos de análise são gerados a partir dos números.
/// </summary>
public static partial class RelatorioMensalPdf
{
    internal const string CorPontos = "#F59E0B";

    private const string SecApresentacao = "mensal-apresentacao";
    private const string SecMes = "mensal-numeros";
    private const string SecIntervencoes = "mensal-intervencoes";
    private const string SecPedidos = "mensal-pedidos";
    private const string SecEquipamento = "mensal-equipamento";
    private const string SecSiga = "mensal-siga";
    private const string SecDisia = "mensal-disia";
    private const string SecAno = "mensal-ano";
    private const string SecReflexao = "mensal-reflexao";
    private const string SecAnexo = "mensal-anexo";

    private static List<string> Capitulos(DadosRelatorioMensal d)
    {
        var lista = new List<string> { SecMes, SecIntervencoes, SecPedidos, SecEquipamento, SecSiga, SecDisia, SecAno, SecReflexao };
        if (d.TemDashboard) lista.Add(SecAnexo);
        return lista;
    }

    private static int Numero(DadosRelatorioMensal d, string seccao) => Capitulos(d).IndexOf(seccao) + 1;

    internal static readonly string[] MesesNomeMaiusc =
        { "Janeiro", "Fevereiro", "Março", "Abril", "Maio", "Junho", "Julho", "Agosto", "Setembro", "Outubro", "Novembro", "Dezembro" };

    internal static string NomeMes(int mes) => MesesNomeMaiusc[mes - 1];
    internal static string NomeMesMin(int mes) => MesesNome[mes - 1];
    private static string MesAno(DadosRelatorioMensal d) => $"{NomeMesMin(d.Mes)} de {d.Ano}";
    private static int MesAnteriorNum(DadosRelatorioMensal d) => d.Mes == 1 ? 12 : d.Mes - 1;

    public static void Gerar(DadosRelatorioMensal dados, byte[] logoMunicipio, byte[] logoDisia, string caminhoDestino) =>
        Compor(dados, logoMunicipio, logoDisia).GeneratePdf(caminhoDestino);

    public static Document Compor(DadosRelatorioMensal d, byte[] logoMunicipio, byte[] logoDisia)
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
                    ComporMesEmNumeros(col, d);
                    col.Item().PageBreak();
                    ComporIntervencoes(col, d);
                    col.Item().PageBreak();
                    ComporPedidos(col, d);
                    ComporEquipamento(col, d);
                    col.Item().PageBreak();
                    ComporSiga(col, d);
                    col.Item().PageBreak();
                    ComporDisia(col, d);
                    col.Item().PageBreak();
                    ComporAno(col, d);
                    col.Item().PageBreak();
                    ComporReflexao(col, d);
                    if (d.TemDashboard)
                    {
                        col.Item().PageBreak();
                        ComporAnexoDashboard(col, d);
                    }
                });
            });
        });
    }

    // =========================================================================================
    // Mapa do concelho
    // =========================================================================================

    /// <summary>Freguesias do concelho com o nº de intervenções nas escolas de cada uma (o valor de
    /// cada escola é dado por <paramref name="valor"/>).</summary>
    internal static List<GraficosSvg.FreguesiaMapa> FreguesiasComValores(DadosRelatorioMensal d, Func<PontoEscola, int> valor)
    {
        var contornos = MapaLeiriaDados.Freguesias.Select(f => f.LonLat).ToList();
        var totais = new int[contornos.Count];
        foreach (var p in d.Pontos)
        {
            var i = GraficosSvg.FreguesiaDoPonto(contornos, p.Longitude, p.Latitude);
            if (i >= 0) totais[i] += valor(p);
        }
        return MapaLeiriaDados.Freguesias.Select((f, i) => new GraficosSvg.FreguesiaMapa(f.NomeCurto, f.LonLat, totais[i])).ToList();
    }

    internal static List<GraficosSvg.PontoMapa> PontosMapa(DadosRelatorioMensal d, Func<PontoEscola, int> valor) =>
        d.Pontos.Select(p => new GraficosSvg.PontoMapa(p.Longitude, p.Latitude, valor(p))).ToList();

    /// <summary>Silhueta do concelho para a capa (fundo escuro): contornos claros e as escolas
    /// intervencionadas no mês em destaque.</summary>
    private static string SilhuetaCapa(double largura, double altura, DadosRelatorioMensal d)
    {
        string F(double v) => GraficosSvg.F(v);
        var pares = MapaLeiriaDados.Freguesias.SelectMany(f => Enumerable.Range(0, f.LonLat.Length / 2).Select(i => (Lon: f.LonLat[2 * i], Lat: f.LonLat[2 * i + 1]))).ToList();
        var lonMin = pares.Min(p => p.Lon); var lonMax = pares.Max(p => p.Lon);
        var latMin = pares.Min(p => p.Lat); var latMax = pares.Max(p => p.Lat);
        var k = Math.Cos((latMin + latMax) / 2 * Math.PI / 180);
        var escala = Math.Min(largura / ((lonMax - lonMin) * k), altura / (latMax - latMin));
        var ox = (largura - (lonMax - lonMin) * k * escala) / 2;
        var oy = (altura - (latMax - latMin) * escala) / 2;
        double X(double lon) => ox + (lon - lonMin) * k * escala;
        double Y(double lat) => oy + (latMax - lat) * escala;

        var sb = new System.Text.StringBuilder();
        sb.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{F(largura)}\" height=\"{F(altura)}\">");
        foreach (var f in MapaLeiriaDados.Freguesias)
        {
            var pts = string.Join(" ", Enumerable.Range(0, f.LonLat.Length / 2).Select(i => $"{F(X(f.LonLat[2 * i]))},{F(Y(f.LonLat[2 * i + 1]))}"));
            sb.Append($"<polygon points=\"{pts}\" fill=\"#FFFFFF\" fill-opacity=\"0.05\" stroke=\"#9FD3F0\" stroke-opacity=\"0.45\" stroke-width=\"0.9\" stroke-linejoin=\"round\" />");
        }
        foreach (var p in d.Pontos.Where(p => p.IntervencoesMes == 0))
            sb.Append($"<circle cx=\"{F(X(p.Longitude))}\" cy=\"{F(Y(p.Latitude))}\" r=\"1.3\" fill=\"#FFFFFF\" fill-opacity=\"0.35\" />");
        foreach (var p in d.Pontos.Where(p => p.IntervencoesMes > 0))
        {
            var r = 2.4 + 1.6 * Math.Sqrt(p.IntervencoesMes);
            sb.Append($"<circle cx=\"{F(X(p.Longitude))}\" cy=\"{F(Y(p.Latitude))}\" r=\"{F(r * 2.2)}\" fill=\"{Turquesa}\" fill-opacity=\"0.12\" />");
            sb.Append($"<circle cx=\"{F(X(p.Longitude))}\" cy=\"{F(Y(p.Latitude))}\" r=\"{F(r)}\" fill=\"{Turquesa}\" fill-opacity=\"0.95\" />");
        }
        sb.Append("</svg>");
        return sb.ToString();
    }

    // =========================================================================================
    // Capa
    // =========================================================================================

    private static void ComporCapa(IContainer container, DadosRelatorioMensal d, byte[] logoMunicipio)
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
                          <stop offset="0.55" stop-color="{Navy}" />
                          <stop offset="1" stop-color="{Azul}" />
                        </linearGradient>
                      </defs>
                      <rect x="0" y="0" width="{F(w)}" height="{F(h)}" fill="#FFFFFF" />
                      <polygon points="0,0 {F(w)},0 {F(w)},{F(h * 0.60)} 0,{F(h * 0.67)}" fill="url(#g)" />
                      <circle cx="{F(w * 0.10)}" cy="{F(h * 0.08)}" r="{F(w * 0.22)}" fill="#FFFFFF" fill-opacity="0.03" />
                      <polygon points="0,{F(h * 0.67)} {F(w)},{F(h * 0.60)} {F(w)},{F(h * 0.615)} 0,{F(h * 0.685)}" fill="{Turquesa}" />
                      <polygon points="0,{F(h * 0.95)} {F(w)},{F(h * 0.91)} {F(w)},{F(h)} 0,{F(h)}" fill="{Navy}" />
                    </svg>
                    """;
            });

            // Silhueta do concelho com as escolas intervencionadas no mês
            layers.Layer().PaddingTop(150).PaddingLeft(318).PaddingRight(24)
                .Height(340).Svg(size => SilhuetaCapa(size.Width, size.Height, d));

            layers.Layer().PaddingTop(64).PaddingHorizontal(56).Column(col =>
            {
                col.Item().Text("MUNICÍPIO DE LEIRIA  ·  DISIA").FontSize(10).FontColor(Turquesa).Bold().LetterSpacing(0.12f);
                col.Item().PaddingTop(30).Text("Relatório Mensal").FontSize(17).FontColor("#9FD3F0");
                col.Item().Text("de Atividades").FontSize(17).FontColor("#9FD3F0");
                col.Item().PaddingTop(10).Text(NomeMes(d.Mes)).FontSize(50).Bold().FontColor(Colors.White).LineHeight(1.0f);
                col.Item().Text(d.Ano.ToString()).FontSize(50).Bold().FontColor(Turquesa).LineHeight(1.0f);
                if (d.FechoDoAno)
                    col.Item().PaddingTop(14).Width(170).Background(Turquesa).PaddingVertical(5).PaddingHorizontal(10)
                        .Text("EDIÇÃO DE FECHO DO ANO").FontSize(8.5f).Bold().FontColor(Navy).LetterSpacing(0.1f);
                col.Item().PaddingTop(16).Width(220).Text(
                        "Apoio informático às escolas e jardins de infância do concelho, pedidos de intervenção, " +
                        "equipamento, plataforma SIGA e atividades da DISIA.")
                    .FontSize(9.5f).FontColor("#C9DCEB").LineHeight(1.4f);
            });

            layers.Layer().PaddingTop(494).PaddingLeft(318).PaddingRight(30).AlignRight()
                .Text(t =>
                {
                    t.Span("●  ").FontSize(8).FontColor(Turquesa);
                    t.Span($"escolas intervencionadas em {NomeMesMin(d.Mes)}").FontSize(7.5f).FontColor("#9FD3F0");
                });

            layers.Layer().PaddingTop(a4.Height * 0.725f).PaddingHorizontal(56).Column(col =>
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
                    NumeroCapa(N(d.Intervencoes), "intervenções nas escolas", Azul);
                    NumeroCapa(N(d.EscolasApoiadas), "escolas e JI apoiados", TurquesaEscuro);
                    NumeroCapa(N(d.PedidosConcluidosNoMes), "pedidos concluídos", Laranja);
                    NumeroCapa(N(d.DisiaServicos), "atividades DISIA", Roxo);
                });
                col.Item().PaddingTop(28).Row(row =>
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

            layers.Layer().AlignBottom().PaddingHorizontal(56).PaddingBottom(16).Row(row =>
            {
                row.RelativeItem().Text("Câmara Municipal de Leiria").FontSize(9).FontColor("#C9DCEB");
                row.RelativeItem().AlignRight().Text($"Emitido em {d.DataGeracao.ToString("d 'de' MMMM 'de' yyyy", Pt)}")
                    .FontSize(9).FontColor("#C9DCEB");
            });
        });
    }

    // =========================================================================================
    // Cabeçalho / rodapé
    // =========================================================================================

    private static void ComporCabecalho(IContainer container, DadosRelatorioMensal d, byte[] logoDisia)
    {
        container.PaddingBottom(10).Column(col =>
        {
            col.Item().Row(row =>
            {
                row.RelativeItem().AlignBottom().Text(t =>
                {
                    t.Span("RELATÓRIO DE ATIVIDADES ").FontSize(8).Bold().FontColor(Azul).LetterSpacing(0.08f);
                    t.Span($"{NomeMes(d.Mes).ToUpper(Pt)} {d.Ano}").FontSize(8).Bold().FontColor(Turquesa).LetterSpacing(0.08f);
                });
                row.AutoItem().AlignBottom().PaddingRight(8).Text("Município de Leiria · DISIA").FontSize(7.5f).FontColor(TextoSuave);
                row.ConstantItem(24).Height(24).Image(logoDisia).FitArea();
            });
            col.Item().PaddingTop(5).Height(1.2f).Background(Contorno);
        });
    }

    private static void ComporRodape(IContainer container, DadosRelatorioMensal d)
    {
        container.PaddingTop(8).Row(row =>
        {
            var divisao = string.IsNullOrWhiteSpace(d.Divisao) ? "DISIA" : d.Divisao;
            row.RelativeItem().Text($"{divisao} — Câmara Municipal de Leiria").FontSize(7).FontColor(TextoSuave);
            row.AutoItem().Text(t =>
            {
                t.DefaultTextStyle(x => x.FontSize(7.5f).FontColor(TextoSuave));
                t.CurrentPageNumber().Bold().FontColor(Azul);
                t.Span(" / ");
                t.TotalPages();
            });
        });
    }

    // =========================================================================================
    // Apresentação e índice
    // =========================================================================================

    private static void ComporApresentacao(ColumnDescriptor col, DadosRelatorioMensal d)
    {
        col.Item().Section(SecApresentacao).PaddingTop(4).Text("Apresentação").FontSize(22).Bold().FontColor(Navy);
        col.Item().PaddingTop(4).PaddingBottom(10).Width(60).Height(3).Background(Turquesa);
        var autor = string.IsNullOrWhiteSpace(d.Autor) ? "" : $", por {d.Autor}";
        var divisao = string.IsNullOrWhiteSpace(d.Divisao) ? "" : $", ao serviço da {d.Divisao}";
        Paragrafo(col, $"Relatório das atividades desempenhadas no mês de {MesAno(d)}{autor}{divisao}.");
        Paragrafo(col,
            "O relatório reúne o apoio informático prestado às escolas e jardins de infância do concelho, o acompanhamento " +
            "dos pedidos de intervenção, a gestão do equipamento, a gestão da plataforma SIGA e as restantes atividades " +
            "da DISIA. Os números, gráficos e mapas são produzidos automaticamente a partir dos registos da aplicação DSM " +
            "(DISIA School Manager) e contam apenas o que aconteceu até " +
            $"{d.DataReferencia.ToString("d 'de' MMMM", Pt)}.");
        if (d.FechoDoAno)
            Destaque(col, "Edição de fecho do ano",
                $"Sendo o último relatório mensal de {d.Ano}, o capítulo «{TituloAno(d)}» apresenta a retrospetiva completa " +
                "do ano: a evolução mês a mês, o território coberto, as áreas de intervenção e os marcos que o definiram.",
                TurquesaEscuro, "#ECFEFF", "●");

        col.Item().PaddingTop(14).Text("Índice").FontSize(16).Bold().FontColor(Navy);
        col.Item().PaddingTop(8);

        void Item(string titulo, string seccao, string descricao)
        {
            var numero = Numero(d, seccao);
            if (numero == 0) return;
            col.Item().SectionLink(seccao).PaddingBottom(7).Row(row =>
            {
                row.ConstantItem(30).Text(numero.ToString("00")).FontSize(13).Bold().FontColor(Turquesa);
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

        Item("O Mês em Números", SecMes, "Indicadores-chave, comparação com o mês anterior e o mês dia a dia");
        Item("Intervenções nas Escolas", SecIntervencoes, "Mapa por freguesia, agrupamentos, áreas de intervenção e escolas apoiadas");
        Item("Pedidos de Intervenção", SecPedidos, "Pedidos recebidos e concluídos, tempos de resposta e evolução no ano");
        Item("Equipamento", SecEquipamento, "Equipamento novo, recolhas para reparação, devoluções e abates");
        Item("Gestão da Plataforma SIGA", SecSiga, "Operações de gestão e suporte à plataforma");
        Item("Atividades da DISIA", SecDisia, "Trabalho realizado para além das intervenções nas escolas");
        Item(TituloAno(d), SecAno, d.FechoDoAno
            ? "O ano em revista: evolução, território, áreas de intervenção e marcos"
            : $"O caminho percorrido de janeiro a {NomeMesMin(d.Mes)}");
        Item("Reflexão Crítica", SecReflexao, "Balanço, desafios, propostas de melhoria e nota final");
        Item("Anexo — Dashboard da Aplicação", SecAnexo, $"Vista geral do Dashboard a {d.DataReferencia.ToString("d 'de' MMMM", Pt)}");
    }

    private static string TituloAno(DadosRelatorioMensal d) =>
        d.FechoDoAno ? $"Retrospetiva de {d.Ano}" : $"Acumulado de {d.Ano}";

    // =========================================================================================
    // 01 — O mês em números
    // =========================================================================================

    /// <summary>Variação face a um valor anterior: texto ("+12%", "−3", "="), cor e sentido.
    /// <paramref name="menorEMelhor"/>: para tempos (descer é bom).</summary>
    internal static (string Texto, string Cor, int Sentido) Variacao(double atual, double anterior, bool menorEMelhor = false, bool volume = true)
    {
        if (Math.Abs(atual - anterior) < 0.05) return ("=", TextoSuave, 0);
        var sentido = atual > anterior ? 1 : -1;
        var bom = menorEMelhor ? sentido < 0 : sentido > 0;
        var cor = volume && !menorEMelhor ? (sentido > 0 ? AzulMedio : TextoSuave) : (bom ? Verde : Vermelho);
        string texto;
        if (anterior > 0)
        {
            var pct = 100.0 * (atual - anterior) / anterior;
            texto = $"{(pct > 0 ? "+" : "−")}{N(Math.Abs(pct))}%";
        }
        else texto = $"+{N(atual, atual % 1 == 0 ? 0 : 1)}";
        return (texto, cor, sentido);
    }

    private static void ComporMesEmNumeros(ColumnDescriptor col, DadosRelatorioMensal d)
    {
        AberturaCapitulo(col, SecMes, Numero(d, SecMes), "O Mês em Números",
            $"Os indicadores essenciais de {MesAno(d)}, a comparação com {NomeMesMin(MesAnteriorNum(d))} e a forma como o " +
            "trabalho se distribuiu ao longo do mês.");

        var pctEscolas = d.TotalEdificios > 0 ? $"{Pct(d.EscolasApoiadas, d.TotalEdificios)} dos {N(d.TotalEdificios)} edifícios" : "";
        Kpis(col,
            (N(d.Intervencoes), "Intervenções nas escolas", DetalheVariacao(d.Intervencoes, d.IntervencoesMesAnterior), Azul),
            (N(d.EscolasApoiadas), "Escolas e JI apoiados", pctEscolas, TurquesaEscuro),
            (N(d.PedidosConcluidosNoMes), "Pedidos concluídos", $"{Plural(d.PedidosRecebidos, "pedido recebido", "pedidos recebidos")}", Laranja),
            (N(d.DisiaServicos), "Atividades da DISIA", DetalheVariacao(d.DisiaServicos, d.DisiaMesAnterior), Roxo));
        Kpis(col,
            (N(d.DiasNoTerreno), "Dias com intervenções", $"{Plural(d.Deslocacoes, "deslocação", "deslocações")} a escolas", AzulMedio),
            (d.KmEstimados > 0 ? N(d.KmEstimados) : "—", "Quilómetros estimados", "ida e volta a partir da sede", Turquesa),
            (N(d.SigaTotal), "Operações na plataforma SIGA", DetalheVariacao(d.SigaTotal, d.SigaMesAnterior), "#0369A1"),
            (d.TempoMedioMes != null ? Dias(d.TempoMedioMes.Value) : "—", "Tempo médio de conclusão",
                "pedidos do mês, sem tempo em espera", Verde));

        // ---- Comparação com o mês anterior ----
        var anterior = NomeMes(MesAnteriorNum(d));
        var linhas = new List<(string Nome, double Anterior, double Atual, bool MenorMelhor, bool Volume, int Casas)>
        {
            ("Intervenções nas escolas", d.IntervencoesMesAnterior, d.Intervencoes, false, true, 0),
            ("Escolas e JI apoiados", d.EscolasMesAnterior, d.EscolasApoiadas, false, true, 0),
            ("Pedidos de intervenção recebidos", d.PedidosMesAnterior, d.PedidosRecebidos, false, true, 0),
            ("Atividades da DISIA", d.DisiaMesAnterior, d.DisiaServicos, false, true, 0),
            ("Operações na plataforma SIGA", d.SigaMesAnterior, d.SigaTotal, false, true, 0),
        };
        if (d.TempoMedioMes != null && d.TempoMedioMesAnterior != null)
            linhas.Add(("Tempo médio de conclusão (dias)", d.TempoMedioMesAnterior.Value, d.TempoMedioMes.Value, true, false, 1));

        col.Item().PaddingTop(4).ShowEntire().Column(bloco =>
        {
            Subtitulo(bloco, $"Comparação com {NomeMesMin(MesAnteriorNum(d))}");
            bloco.Item().Table(t =>
            {
                t.ColumnsDefinition(c =>
                {
                    c.RelativeColumn(3.2f);
                    c.RelativeColumn(1.2f);
                    c.RelativeColumn(1.2f);
                    c.RelativeColumn(1.5f);
                });
                t.Header(h =>
                {
                    h.Cell().Element(CelulaCabecalho).Text("Indicador").FontSize(7.5f).Bold().FontColor(Colors.White);
                    h.Cell().Element(CelulaCabecalho).AlignCenter().Text(anterior).FontSize(7.5f).Bold().FontColor(Colors.White);
                    h.Cell().Element(CelulaCabecalho).AlignCenter().Text(NomeMes(d.Mes)).FontSize(7.5f).Bold().FontColor(Colors.White);
                    h.Cell().Element(CelulaCabecalho).AlignCenter().Text("Variação").FontSize(7.5f).Bold().FontColor(Colors.White);
                });
                for (var i = 0; i < linhas.Count; i++)
                {
                    var l = linhas[i];
                    var n = i;
                    var (texto, cor, sentido) = Variacao(l.Atual, l.Anterior, l.MenorMelhor, l.Volume);
                    t.Cell().Element(c => CelulaDados(c, n)).Text(l.Nome).FontSize(8).Bold().FontColor(Navy);
                    t.Cell().Element(c => CelulaDados(c, n)).AlignCenter().Text(N(l.Anterior, l.Casas)).FontSize(8).FontColor(TextoSuave);
                    t.Cell().Element(c => CelulaDados(c, n)).AlignCenter().Text(N(l.Atual, l.Casas)).FontSize(8).Bold().FontColor(Navy);
                    t.Cell().Element(c => CelulaDados(c, n)).AlignCenter().Row(r =>
                    {
                        r.RelativeItem();
                        r.ConstantItem(9).AlignMiddle().Height(9).Svg(size => GraficosSvg.SetaVariacao(size.Width, sentido, cor));
                        r.AutoItem().PaddingLeft(4).Text(texto).FontSize(8).Bold().FontColor(cor);
                        r.RelativeItem();
                    });
                }
            });
            Legenda(bloco, "Tabela 1 — Indicadores do mês face ao mês anterior. Nos tempos de conclusão, descer é positivo (verde).");
        });

        // ---- Calendário ----
        col.Item().ShowEntire().Column(bloco =>
        {
            Subtitulo(bloco, "O mês dia a dia");
            bloco.Item().Height(GraficosSvg.AlturaCalendario(PageSizes.A4.Width - 2 * 48.2, d.Ano, d.Mes) + 2)
                .Svg(size => GraficosSvg.CalendarioMes(size.Width, d.Ano, d.Mes, d.IntervencoesPorDia, d.DisiaPorDia, Azul, Roxo));
            bloco.Item().PaddingTop(4).Row(r =>
            {
                r.AutoItem().Width(10).Height(8).Background(Azul);
                r.AutoItem().PaddingLeft(4).PaddingRight(14).Text("nº de intervenções nas escolas (cor mais intensa = mais intervenções)").FontSize(7).FontColor(TextoSuave);
                r.AutoItem().Width(8).Height(8).Background(Roxo);
                r.AutoItem().PaddingLeft(4).Text("atividades da DISIA nesse dia").FontSize(7).FontColor(TextoSuave);
            });
            Legenda(bloco, $"Figura 1 — Calendário de {MesAno(d)}.");
        });
        Paragrafo(col, TextoCalendario(d));

        Lista(col, Destaques(d), Turquesa, "Destaques do mês");
    }

    private static string DetalheVariacao(double atual, double anterior)
    {
        if (anterior <= 0 && atual <= 0) return "sem registos no mês anterior";
        if (anterior <= 0) return "sem registos no mês anterior";
        var (texto, _, sentido) = Variacao(atual, anterior);
        return sentido == 0 ? "igual ao mês anterior" : $"{texto} face ao mês anterior";
    }

    private static string TextoCalendario(DadosRelatorioMensal d)
    {
        if (d.Intervencoes == 0 && d.Atividades.Count == 0)
            return "Não há intervenções nem atividades da DISIA registadas neste mês.";
        var frases = new List<string>();
        var diasComTrabalho = Enumerable.Range(0, d.IntervencoesPorDia.Length)
            .Count(i => d.IntervencoesPorDia[i] > 0 || (i < d.DisiaPorDia.Length && d.DisiaPorDia[i] > 0));
        var diasUteis = Enumerable.Range(1, DateTime.DaysInMonth(d.Ano, d.Mes))
            .Count(dia => new DateTime(d.Ano, d.Mes, dia) is var dt && dt.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday && dt <= d.DataReferencia);
        frases.Add($"Houve trabalho registado em {Plural(diasComTrabalho, "dia", "dias")} do mês" +
                   (diasUteis > 0 ? $" ({N(diasUteis)} dias úteis decorridos)" : "") + ".");
        if (d.Intervencoes > 0)
        {
            var max = d.IntervencoesPorDia.Max();
            var dia = Array.IndexOf(d.IntervencoesPorDia, max) + 1;
            var data = new DateTime(d.Ano, d.Mes, dia);
            frases.Add($"O dia mais intenso foi {data.ToString("dddd, d 'de' MMMM", Pt)}, com {Plural(max, "intervenção", "intervenções")}.");
            var nomes = new[] { "segunda-feira", "terça-feira", "quarta-feira", "quinta-feira", "sexta-feira" };
            var topo = Array.IndexOf(d.PorDiaSemana, d.PorDiaSemana.Max());
            if (d.PorDiaSemana.Max() > 0 && d.PorDiaSemana.Count(v => v == d.PorDiaSemana.Max()) == 1)
                frases.Add($"Por dia da semana, a {nomes[topo]} concentrou mais intervenções ({N(d.PorDiaSemana[topo])}).");
        }
        return string.Join(" ", frases);
    }

    private static List<string> Destaques(DadosRelatorioMensal d)
    {
        var lista = new List<string>();
        if (d.Intervencoes > 0)
        {
            var agr = d.Agrupamentos.FirstOrDefault(a => a.Total > 0);
            lista.Add($"{Plural(d.Intervencoes, "intervenção", "intervenções")} em {Plural(d.EscolasApoiadas, "escola", "escolas")} de " +
                      $"{Plural(d.AgrupamentosEnvolvidos, "agrupamento", "agrupamentos")}" +
                      (agr != null ? $"; o agrupamento {agr.Abreviatura} foi o mais apoiado ({N(agr.Total)})." : "."));
            var cat = d.Categorias.FirstOrDefault();
            if (cat != null)
                lista.Add($"A área mais trabalhada foi {cat.Nome} ({N(cat.Valor)}), seguida de " +
                          (d.Categorias.Count > 1 ? $"{d.Categorias[1].Nome} ({N(d.Categorias[1].Valor)})." : "nenhuma outra área."));
            if (d.MediaMensalIntervencoes > 0 && d.Mes > 1)
            {
                var acima = d.Intervencoes >= d.MediaMensalIntervencoes;
                lista.Add($"O mês ficou {(acima ? "acima" : "abaixo")} da média mensal do ano ({N(d.MediaMensalIntervencoes, 1)} intervenções por mês).");
            }
        }
        if (d.PedidosRecebidos > 0 || d.PedidosConcluidosNoMes > 0)
            lista.Add($"{Plural(d.PedidosConcluidosNoMes, "pedido concluído", "pedidos concluídos")} e " +
                      $"{Plural(d.PedidosRecebidos, "pedido recebido", "pedidos recebidos")}" +
                      (d.PedidosConcluidosNoMes > d.PedidosRecebidos ? " — o mês reduziu os pedidos acumulados." : ".") +
                      (d.TempoMedioMes != null ? $" Tempo médio de conclusão: {Dias(d.TempoMedioMes.Value)}." : ""));
        if (d.KmEstimados > 0)
            lista.Add($"Cerca de {N(d.KmEstimados)} km percorridos em {Plural(d.Deslocacoes, "deslocação", "deslocações")} às escolas, em {Plural(d.DiasNoTerreno, "dia", "dias")} no terreno.");
        if (d.DisiaServicos > 0)
        {
            var c = d.DisiaPorCategoria.FirstOrDefault();
            lista.Add($"{Plural(d.DisiaServicos, "atividade", "atividades")} da DISIA" + (c != null ? $", sobretudo de {c.Nome.ToLower(Pt)} ({N(c.Valor)})." : "."));
        }
        if (d.SigaTotal > 0)
            lista.Add($"{Plural(d.SigaTotal, "operação", "operações")} de gestão na plataforma SIGA.");
        if (d.NovosEntregues > 0)
            lista.Add($"{Plural(d.NovosEntregues, "equipamento novo instalado", "equipamentos novos instalados")} em {Plural(d.EscolasComNovos, "escola", "escolas")}.");
        if (lista.Count == 0) lista.Add("Sem atividade registada neste mês.");
        return lista;
    }
}
