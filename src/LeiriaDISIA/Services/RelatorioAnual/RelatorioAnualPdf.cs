using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace LeiriaDISIA.Services.RelatorioAnual;

/// <summary>
/// Relatório Anual de Atividades em PDF (A4 retrato). Desenha apenas a partir de
/// <see cref="RelatorioAnualDados"/> (ver <see cref="RelatorioAnualColetor"/>), sem acesso à base
/// de dados. Estrutura: capa, índice, sumário executivo, um capítulo por área de trabalho
/// (intervenções, agrupamentos, tipologia, escolas, pedidos, equipamento, atividades DISIA, SIGA,
/// logística) e conclusões/perspetivas. Todos os textos de análise são gerados a partir dos números,
/// para o relatório continuar correto de ano para ano.
///
/// Identidade visual igual à do Relatório Mensal (navy/azul/turquesa, Segoe UI, logótipos do
/// Município e da DISIA), com cartões, destaques e gráficos vetoriais (ver <see cref="GraficosSvg"/>).
/// </summary>
public static partial class RelatorioAnualPdf
{
    // ---- Paleta (a mesma base do relatório mensal) ----
    internal const string Navy = "#0F2A44";
    internal const string Azul = "#1F4E79";
    internal const string AzulMedio = "#2E75B6";
    internal const string Turquesa = "#2AB7CA";
    internal const string TurquesaEscuro = "#0E8A9B";
    internal const string Laranja = "#F59E0B";
    internal const string Verde = "#16A34A";
    internal const string Vermelho = "#DC2626";
    internal const string Roxo = "#7C3AED";
    internal const string Texto = "#334155";
    internal const string TextoSuave = "#64748B";
    internal const string Fundo = "#F8FAFC";
    internal const string FundoAzul = "#EEF5FB";
    internal const string Contorno = "#E2E8F0";

    internal static readonly CultureInfo Pt = new("pt-PT");
    internal static readonly string[] MesesCurto = { "Jan", "Fev", "Mar", "Abr", "Mai", "Jun", "Jul", "Ago", "Set", "Out", "Nov", "Dez" };
    internal static readonly string[] MesesNome = { "janeiro", "fevereiro", "março", "abril", "maio", "junho", "julho", "agosto", "setembro", "outubro", "novembro", "dezembro" };
    internal static readonly string[] DiasSemana = { "Segunda", "Terça", "Quarta", "Quinta", "Sexta" };

    // ---- Secções (índice com nº de página real) ----
    private const string SecApresentacao = "anual-apresentacao";
    private const string SecSumario = "anual-sumario";
    private const string SecIntervencoes = "anual-intervencoes";
    private const string SecAgrupamentos = "anual-agrupamentos";
    private const string SecTipologia = "anual-tipologia";
    private const string SecEscolas = "anual-escolas";
    private const string SecPedidos = "anual-pedidos";
    private const string SecEquipamento = "anual-equipamento";
    private const string SecDisia = "anual-disia";
    private const string SecSiga = "anual-siga";
    private const string SecLogistica = "anual-logistica";
    private const string SecComparacao = "anual-comparacao";
    private const string SecConclusoes = "anual-conclusoes";
    private const string SecNotas = "anual-notas";

    /// <summary>Capítulos incluídos, pela ordem do documento — a versão "Escolas" não tem o das
    /// Atividades da DISIA. O número de cada capítulo (abertura e índice) vem desta lista.</summary>
    private static List<string> Capitulos(RelatorioAnualDados d)
    {
        var lista = new List<string> { SecSumario, SecIntervencoes, SecAgrupamentos, SecTipologia, SecEscolas, SecPedidos, SecEquipamento };
        if (!d.ApenasEscolas) lista.Add(SecDisia);
        lista.AddRange(new[] { SecSiga, SecLogistica });
        if (d.AnoAnterior != null) lista.Add(SecComparacao);
        lista.Add(SecConclusoes);
        return lista;
    }

    private static int NumeroCapitulo(RelatorioAnualDados d, string seccao) => Capitulos(d).IndexOf(seccao) + 1;

    public static void Gerar(RelatorioAnualDados dados, byte[] logoMunicipio, byte[] logoDisia, string caminhoDestino) =>
        Compor(dados, logoMunicipio, logoDisia).GeneratePdf(caminhoDestino);

    public static QuestPDF.Fluent.Document Compor(RelatorioAnualDados d, byte[] logoMunicipio, byte[] logoDisia)
    {
        QuestPDF.Settings.License = LicenseType.Community;

        return QuestPDF.Fluent.Document.Create(container =>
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
                    ComporIndice(col, d);
                    col.Item().PageBreak();
                    ComporSumarioExecutivo(col, d);
                    col.Item().PageBreak();
                    ComporIntervencoes(col, d);
                    col.Item().PageBreak();
                    ComporAgrupamentos(col, d);
                    col.Item().PageBreak();
                    ComporTipologia(col, d);
                    col.Item().PageBreak();
                    ComporEscolas(col, d);
                    col.Item().PageBreak();
                    ComporPedidos(col, d);
                    col.Item().PageBreak();
                    ComporEquipamento(col, d);
                    col.Item().PageBreak();
                    if (!d.ApenasEscolas)
                    {
                        ComporAtividadesDisia(col, d);
                        col.Item().PageBreak();
                    }
                    ComporSiga(col, d);
                    col.Item().PageBreak();
                    ComporLogistica(col, d);
                    col.Item().PageBreak();
                    if (d.AnoAnterior != null)
                    {
                        ComporComparacao(col, d);
                        col.Item().PageBreak();
                    }
                    ComporConclusoes(col, d);
                    ComporNotas(col, d);
                });
            });
        });
    }

    // =========================================================================================
    // Capa
    // =========================================================================================

    private static void ComporCapa(IContainer container, RelatorioAnualDados d, byte[] logoMunicipio)
    {
        var a4 = PageSizes.A4;
        container.Width(a4.Width).Height(a4.Height).Layers(layers =>
        {
            layers.PrimaryLayer().Svg(size =>
            {
                string F(double v) => GraficosSvg.F(v);
                var w = size.Width; var h = size.Height;
                // Fundo navy na metade superior com formas geométricas suaves (círculos e faixas),
                // faixa turquesa diagonal e base branca.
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
                      <circle cx="{F(w * 0.92)}" cy="{F(h * 0.30)}" r="{F(w * 0.18)}" fill="{Turquesa}" fill-opacity="0.10" />
                      <circle cx="{F(w * 0.08)}" cy="{F(h * 0.50)}" r="{F(w * 0.12)}" fill="#FFFFFF" fill-opacity="0.03" />
                      <polygon points="0,{F(h * 0.64)} {F(w)},{F(h * 0.56)} {F(w)},{F(h * 0.575)} 0,{F(h * 0.655)}" fill="{Turquesa}" />
                      <polygon points="0,{F(h * 0.94)} {F(w)},{F(h * 0.90)} {F(w)},{F(h)} 0,{F(h)}" fill="{Navy}" />
                    </svg>
                    """;
            });

            // Título
            layers.Layer().PaddingTop(70).PaddingHorizontal(56).Column(col =>
            {
                col.Item().Text("MUNICÍPIO DE LEIRIA  ·  DISIA").FontSize(10).FontColor(Turquesa).Bold().LetterSpacing(0.12f);
                col.Item().PaddingTop(26).Text("Relatório Anual").FontSize(40).Bold().FontColor(Colors.White);
                col.Item().Text("de Atividades").FontSize(40).FontColor("#9FD3F0");
                col.Item().PaddingTop(4).Text(d.Ano.ToString()).FontSize(92).Bold().FontColor(Turquesa).LineHeight(1.0f);
                col.Item().PaddingTop(6).Width(320).Text(d.ApenasEscolas
                        ? "Apoio informático às escolas e jardins de infância do concelho — intervenções, pedidos, equipamento e plataforma SIGA."
                        : "Gestão informática da rede escolar municipal — intervenções, equipamento, pedidos, plataforma SIGA e atividades da DISIA.")
                    .FontSize(11).FontColor("#C9DCEB").LineHeight(1.4f);
            });

            // Faixa de números-chave sobre a zona branca
            layers.Layer().PaddingTop(PageSizes.A4.Height * 0.70f).PaddingHorizontal(56).Column(col =>
            {
                col.Item().Row(row =>
                {
                    void Numero(string valor, string rotulo, string cor)
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text(valor).FontSize(26).Bold().FontColor(cor);
                            c.Item().Text(rotulo).FontSize(8.5f).FontColor(TextoSuave);
                        });
                    }
                    Numero(N(d.Intervencoes.Total), "intervenções nas escolas", Azul);
                    Numero(N(d.Escolas.Intervencionadas), "escolas e JI apoiados", TurquesaEscuro);
                    Numero(N(d.Pedidos.Recebidos), "pedidos de intervenção", Laranja);
                    if (d.ApenasEscolas)
                        Numero(N(d.Logistica.DiasComIntervencoes), "dias de trabalho nas escolas", Roxo);
                    else
                        Numero(N(d.AtividadesDisia.Total), "atividades DISIA", Roxo);
                });
                col.Item().PaddingTop(30).Row(row =>
                {
                    row.ConstantItem(170).Height(44).AlignLeft().AlignMiddle().Image(logoMunicipio).FitArea();
                    row.RelativeItem().PaddingLeft(20).AlignMiddle().Column(c =>
                    {
                        c.Item().Text(d.Autor).FontSize(12).Bold().FontColor(Navy);
                        c.Item().Text(d.Divisao).FontSize(9).FontColor(TextoSuave);
                        var contactos = string.Join("  ·  ", new[] { d.Telefone, d.Email }.Where(s => !string.IsNullOrWhiteSpace(s)));
                        if (contactos.Length > 0) c.Item().Text(contactos).FontSize(9).FontColor(TextoSuave);
                    });
                });
            });

            layers.Layer().AlignBottom().PaddingHorizontal(56).PaddingBottom(18).Row(row =>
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

    private static void ComporCabecalho(IContainer container, RelatorioAnualDados d, byte[] logoDisia)
    {
        container.PaddingBottom(10).Column(col =>
        {
            col.Item().Row(row =>
            {
                row.RelativeItem().AlignBottom().Text(t =>
                {
                    t.Span(d.ApenasEscolas ? "RELATÓRIO ANUAL · APOIO ÀS ESCOLAS " : "RELATÓRIO ANUAL DE ATIVIDADES ")
                        .FontSize(8).Bold().FontColor(Azul).LetterSpacing(0.08f);
                    t.Span(d.Ano.ToString()).FontSize(8).Bold().FontColor(Turquesa).LetterSpacing(0.08f);
                });
                row.AutoItem().AlignBottom().PaddingRight(8).Text("Município de Leiria · DISIA").FontSize(7.5f).FontColor(TextoSuave);
                row.ConstantItem(24).Height(24).Image(logoDisia).FitArea();
            });
            col.Item().PaddingTop(5).Height(1.2f).Background(Contorno);
        });
    }

    private static void ComporRodape(IContainer container, RelatorioAnualDados d)
    {
        container.PaddingTop(8).Row(row =>
        {
            row.RelativeItem().Text($"{d.Divisao} — Câmara Municipal de Leiria").FontSize(7).FontColor(TextoSuave);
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
    // Índice e apresentação
    // =========================================================================================

    private static void ComporIndice(ColumnDescriptor col, RelatorioAnualDados d)
    {
        col.Item().Section(SecApresentacao).PaddingTop(4).Text("Apresentação").FontSize(22).Bold().FontColor(Navy);
        col.Item().PaddingTop(4).PaddingBottom(10).Width(60).Height(3).Background(Turquesa);
        Paragrafo(col,
            $"Este relatório apresenta o trabalho realizado em {d.Ano} na gestão informática da rede escolar do " +
            "concelho de Leiria — o apoio técnico às escolas e jardins de infância, a gestão do parque informático, " +
            (d.ApenasEscolas
                ? "o acompanhamento dos pedidos de intervenção e a gestão da plataforma SIGA."
                : "o acompanhamento dos pedidos de intervenção, a gestão da plataforma SIGA e as restantes atividades " +
                  "desenvolvidas no âmbito da DISIA."));
        Paragrafo(col,
            "Todos os números, gráficos e análises foram produzidos automaticamente a partir dos registos da " +
            "aplicação DSM (DISIA School Manager), que concentra a informação do dia a dia: cada intervenção, " +
            "pedido, equipamento e atividade. Assim, os valores aqui apresentados são rastreáveis até ao registo " +
            "de origem e coerentes com os relatórios mensais já entregues.");

        col.Item().PaddingTop(16).Text("Índice").FontSize(16).Bold().FontColor(Navy);
        col.Item().PaddingTop(8);

        void Item(string titulo, string seccao, string descricao)
        {
            var numero = NumeroCapitulo(d, seccao);
            if (numero == 0) return; // capítulo não incluído nesta versão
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

        Item("Sumário Executivo", SecSumario, "Os grandes números do ano e os principais destaques");
        Item("Intervenções nas Escolas", SecIntervencoes, "Evolução mensal, ritmo semanal, cobertura e resolução");
        Item("Análise por Agrupamento", SecAgrupamentos, "Distribuição, cobertura das escolas e sazonalidade");
        Item("Tipologia das Intervenções", SecTipologia, "Áreas técnicas intervencionadas e o seu peso relativo");
        Item("Escolas com Maior Necessidade de Apoio", SecEscolas, "As escolas mais intervencionadas e a concentração do apoio");
        Item("Pedidos de Intervenção", SecPedidos, "Volume, capacidade de resposta e tempos de conclusão");
        Item("Parque Informático e Equipamento", SecEquipamento, "Inventário, idade, sistemas operativos, reparações e novo equipamento");
        Item("Atividades da DISIA", SecDisia, "Trabalho realizado para além das intervenções nas escolas");
        Item("Gestão da Plataforma SIGA", SecSiga, "Suporte técnico e funcional à plataforma");
        Item("Logística e Território", SecLogistica, "Deslocações, dias no terreno e distâncias percorridas");
        Item($"Comparação com {d.Ano - 1}", SecComparacao, "Evolução dos principais indicadores face ao ano anterior");
        Item("Conclusões e Perspetivas", SecConclusoes, "Balanço do ano e propostas para o próximo");
    }

    // =========================================================================================
    // Componentes reutilizáveis
    // =========================================================================================

    internal static string N(double v, int casas = 0) => GraficosSvg.N(v, casas);
    internal static string Pct(double parte, double total, int casas = 0) => total <= 0 ? "0%" : $"{N(100.0 * parte / total, casas)}%";
    /// <summary>"1 abate" / "3 abates".</summary>
    internal static string Plural(int n, string singular, string plural) => $"{N(n)} {(n == 1 ? singular : plural)}";

    internal static string Dias(double v) => v < 0.95 ? "menos de 1 dia" : Math.Abs(v - 1) < 0.05 ? "1 dia" : $"{N(v, 1)} dias";

    /// <summary>Abertura de capítulo: número grande, título, linha de cor e texto de introdução.</summary>
    internal static void AberturaCapitulo(ColumnDescriptor col, string seccao, int numero, string titulo, string introducao)
    {
        col.Item().Section(seccao).Row(row =>
        {
            row.AutoItem().PaddingRight(12).Text(numero.ToString("00")).FontSize(34).Bold().FontColor(Turquesa).LineHeight(1.0f);
            row.RelativeItem().AlignBottom().PaddingBottom(4).Text(titulo).FontSize(20).Bold().FontColor(Navy).LineHeight(1.1f);
        });
        col.Item().PaddingTop(6).PaddingBottom(10).Row(row =>
        {
            row.ConstantItem(60).Height(3).Background(Turquesa);
            row.RelativeItem().PaddingTop(1).Height(1).Background(Contorno);
        });
        col.Item().PaddingBottom(12).Text(introducao).FontSize(10).FontColor(TextoSuave).LineHeight(1.4f).Justify();
    }

    /// <summary>Subtítulo de secção. Para nunca ficar "órfão" no fundo de uma página, é sempre
    /// colocado dentro do mesmo bloco indivisível (ShowEntire) que o gráfico, a tabela ou o
    /// primeiro parágrafo/item que introduz — ver <see cref="SubtituloComParagrafo"/> e
    /// <see cref="Lista"/>.</summary>
    internal static void Subtitulo(ColumnDescriptor col, string texto)
    {
        col.Item().PaddingTop(10).PaddingBottom(6).Row(row =>
        {
            row.ConstantItem(4).Height(13).Background(Turquesa);
            row.RelativeItem().PaddingLeft(7).Text(texto).FontSize(12).Bold().FontColor(Navy);
        });
    }

    internal static void SubtituloComParagrafo(ColumnDescriptor col, string titulo, string texto) =>
        col.Item().ShowEntire().Column(c =>
        {
            Subtitulo(c, titulo);
            Paragrafo(c, texto);
        });

    internal static void Paragrafo(ColumnDescriptor col, string texto) =>
        col.Item().PaddingBottom(7).Text(texto).FontSize(9.5f).FontColor(Texto).LineHeight(1.4f).Justify();

    internal static void Legenda(ColumnDescriptor col, string texto) =>
        col.Item().PaddingTop(2).PaddingBottom(10).AlignCenter().Text(texto).FontSize(7.5f).Italic().FontColor(TextoSuave);

    /// <summary>Linha de cartões KPI (valor grande, rótulo e detalhe opcional), com fundo
    /// arredondado e faixa de cor à esquerda.</summary>
    internal static void Kpis(ColumnDescriptor col, params (string Valor, string Rotulo, string Detalhe, string Cor)[] kpis)
    {
        // ShowEntire + MinHeight (e não Height fixa): se o texto de um cartão precisar de mais
        // espaço, a linha cresce em vez de "transbordar" para a página seguinte — o que deixava
        // fundos de cartões vazios no topo da página seguinte.
        col.Item().PaddingBottom(10).ShowEntire().Row(row =>
        {
            for (var i = 0; i < kpis.Length; i++)
            {
                var k = kpis[i];
                if (i > 0) row.ConstantItem(8);
                row.RelativeItem().MinHeight(66).Layers(l =>
                {
                    l.Layer().Svg(size => GraficosSvg.Cartao(size.Width, size.Height, "#FFFFFF", Contorno, k.Cor));
                    l.PrimaryLayer().PaddingLeft(13).PaddingRight(8).PaddingVertical(8).Column(c =>
                    {
                        c.Item().Text(k.Valor).FontSize(20).Bold().FontColor(k.Cor).LineHeight(1.0f);
                        c.Item().PaddingTop(4).Text(k.Rotulo).FontSize(8).Bold().FontColor(Navy).LineHeight(1.15f);
                        if (!string.IsNullOrWhiteSpace(k.Detalhe))
                            c.Item().PaddingTop(1).Text(k.Detalhe).FontSize(7).FontColor(TextoSuave).LineHeight(1.15f);
                    });
                });
            }
        });
    }

    /// <summary>Caixa de destaque ("Leitura", "Em destaque", "Atenção"), com fundo suave e ícone.</summary>
    internal static void Destaque(ColumnDescriptor col, string titulo, string texto, string cor = AzulMedio, string fundo = FundoAzul, string icone = "●")
    {
        col.Item().PaddingBottom(10).ShowEntire().Layers(l =>
        {
            l.Layer().Svg(size => GraficosSvg.Cartao(size.Width, size.Height, fundo, fundo, cor, 6));
            l.PrimaryLayer().PaddingLeft(14).PaddingRight(12).PaddingVertical(9).Column(c =>
            {
                c.Item().Text(t =>
                {
                    t.Span($"{icone}  ").FontSize(8).FontColor(cor);
                    t.Span(titulo.ToUpper(Pt)).FontSize(8).Bold().FontColor(cor).LetterSpacing(0.06f);
                });
                c.Item().PaddingTop(3).Text(texto).FontSize(9.2f).FontColor(Texto).LineHeight(1.4f).Justify();
            });
        });
    }

    /// <summary>Lista com marcadores coloridos. Com <paramref name="titulo"/>, o subtítulo fica no
    /// mesmo bloco que os dois primeiros itens (nunca sozinho no fundo da página).</summary>
    internal static void Lista(ColumnDescriptor col, IEnumerable<string> itens, string cor = Turquesa, string? titulo = null)
    {
        void Item(ColumnDescriptor c, string item) => c.Item().PaddingBottom(5).Row(row =>
        {
            row.ConstantItem(14).PaddingTop(4).Width(6).Height(6).Background(cor);
            row.RelativeItem().Text(item).FontSize(9.3f).FontColor(Texto).LineHeight(1.38f).Justify();
        });

        var lista = itens.ToList();
        var primeiros = titulo == null ? 0 : Math.Min(2, lista.Count);
        if (titulo != null)
            col.Item().ShowEntire().Column(c =>
            {
                Subtitulo(c, titulo);
                foreach (var item in lista.Take(primeiros)) Item(c, item);
            });
        foreach (var item in lista.Skip(primeiros)) Item(col, item);
    }

    /// <summary>Gráfico SVG com altura fixa, ocupando a largura disponível.</summary>
    internal static void Grafico(ColumnDescriptor col, float altura, Func<double, double, string> desenhar) =>
        col.Item().Height(altura).Svg(size => desenhar(size.Width, size.Height));

    /// <summary>Cartão branco com título pequeno, para colocar gráficos lado a lado.</summary>
    internal static void Painel(IContainer container, string titulo, Action<ColumnDescriptor> conteudo)
    {
        container.Layers(l =>
        {
            l.Layer().Svg(size => GraficosSvg.Cartao(size.Width, size.Height, "#FFFFFF", Contorno));
            l.PrimaryLayer().Padding(10).Column(c =>
            {
                c.Item().PaddingBottom(6).Text(titulo).FontSize(9).Bold().FontColor(Navy);
                conteudo(c);
            });
        });
    }

    internal static IContainer CelulaCabecalho(IContainer c) =>
        c.Background(Navy).PaddingVertical(5).PaddingHorizontal(6);

    internal static IContainer CelulaDados(IContainer c, int linha) =>
        c.Background(linha % 2 == 0 ? "#FFFFFF" : Fundo).BorderBottom(0.5f).BorderColor(Contorno)
         .PaddingVertical(4).PaddingHorizontal(6);

    internal static void SemRegistos(ColumnDescriptor col, string texto) =>
        col.Item().PaddingVertical(10).Background(Fundo).Padding(14).AlignCenter()
            .Text(texto).FontSize(9).Italic().FontColor(TextoSuave);
}
