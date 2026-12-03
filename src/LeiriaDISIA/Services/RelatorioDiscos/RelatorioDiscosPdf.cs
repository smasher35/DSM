using LeiriaDISIA.Services.RelatorioAnual;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using static LeiriaDISIA.Services.RelatorioAnual.RelatorioAnualPdf;

namespace LeiriaDISIA.Services.RelatorioDiscos;

/// <summary>
/// Relatório "Diagnóstico de Armazenamento do Parque Informático" em PDF (A4 retrato): compara os
/// computadores (secretária, mini PC e portáteis) com discos lentos (HDD) e rápidos (SSD e NVMe),
/// cruza o tipo de disco com a idade, memória, processador, sistema operativo e localização, e
/// propõe um plano de upgrade, com a lista dos computadores a intervencionar.
///
/// Desenha apenas a partir de <see cref="RelatorioDiscosDados"/>. Usa a identidade visual e os
/// componentes do Relatório Anual (<see cref="RelatorioAnualPdf"/>, <see cref="GraficosSvg"/>).
/// Todos os textos de análise são gerados a partir dos números.
/// </summary>
public static partial class RelatorioDiscosPdf
{
    // ---- Cores das tecnologias e das ações ----
    internal const string CorHdd = "#DC2626";
    internal const string CorSsd = "#2E75B6";
    internal const string CorNvme = "#0E8A9B";
    internal const string CorSemInfo = "#94A3B8";
    internal const string CorAcaoSsd = "#16A34A";
    internal const string CorAcaoSsdMemoria = "#F59E0B";
    internal const string CorAcaoSubstituicao = "#9F1239";

    // ---- Secções (índice com nº de página real) ----
    private const string SecApresentacao = "discos-apresentacao";
    private const string SecSumario = "discos-sumario";
    private const string SecTecnologia = "discos-tecnologia";
    private const string SecTipos = "discos-tipos";
    private const string SecCorrelacoes = "discos-correlacoes";
    private const string SecTerritorio = "discos-territorio";
    private const string SecPlano = "discos-plano";
    private const string SecLista = "discos-lista";
    private const string SecConclusoes = "discos-conclusoes";

    private static readonly string[] Capitulos =
        { SecSumario, SecTecnologia, SecTipos, SecCorrelacoes, SecTerritorio, SecPlano, SecLista, SecConclusoes };

    private static int Numero(string seccao) => Array.IndexOf(Capitulos, seccao) + 1;

    public static void Gerar(RelatorioDiscosDados dados, byte[] logoMunicipio, byte[] logoDisia, string caminhoDestino) =>
        Compor(dados, logoMunicipio, logoDisia).GeneratePdf(caminhoDestino);

    public static Document Compor(RelatorioDiscosDados d, byte[] logoMunicipio, byte[] logoDisia)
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
                    ComporSumario(col, d);
                    col.Item().PageBreak();
                    ComporTecnologia(col, d);
                    col.Item().PageBreak();
                    ComporTipos(col, d);
                    col.Item().PageBreak();
                    ComporCorrelacoes(col, d);
                    col.Item().PageBreak();
                    ComporTerritorio(col, d);
                    col.Item().PageBreak();
                    ComporPlano(col, d);
                    col.Item().PageBreak();
                    ComporLista(col, d);
                    col.Item().PageBreak();
                    ComporConclusoes(col, d);
                });
            });
        });
    }

    // =========================================================================================
    // Capa
    // =========================================================================================

    private static void ComporCapa(IContainer container, RelatorioDiscosDados d, byte[] logoMunicipio)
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
                      <circle cx="{F(w * 0.08)}" cy="{F(h * 0.50)}" r="{F(w * 0.12)}" fill="#FFFFFF" fill-opacity="0.03" />
                      <polygon points="0,{F(h * 0.64)} {F(w)},{F(h * 0.56)} {F(w)},{F(h * 0.575)} 0,{F(h * 0.655)}" fill="{Turquesa}" />
                      <polygon points="0,{F(h * 0.94)} {F(w)},{F(h * 0.90)} {F(w)},{F(h)} 0,{F(h)}" fill="{Navy}" />
                    </svg>
                    """;
            });

            // Anel com a % de computadores com disco rápido, no canto superior direito
            layers.Layer().PaddingTop(178).PaddingRight(52).AlignRight().Width(150).Height(150)
                .Svg(size => AnelCapa(size.Width, d.ComInformacao == 0 ? 0 : 100.0 * d.Rapidos / d.ComInformacao));

            layers.Layer().PaddingTop(70).PaddingHorizontal(56).Column(col =>
            {
                col.Item().Text("MUNICÍPIO DE LEIRIA  ·  DISIA").FontSize(10).FontColor(Turquesa).Bold().LetterSpacing(0.12f);
                col.Item().PaddingTop(26).Text("Diagnóstico de").FontSize(36).FontColor("#9FD3F0");
                col.Item().Text("Armazenamento").FontSize(40).Bold().FontColor(Colors.White);
                col.Item().PaddingTop(2).Text("do Parque Informático").FontSize(24).FontColor(Colors.White);
                col.Item().PaddingTop(18).Width(300).Text(
                        "Discos lentos (HDD) e discos rápidos (SSD e NVMe) nos computadores das escolas — " +
                        "onde estão, que relação têm com as restantes características e que computadores precisam de upgrade.")
                    .FontSize(11).FontColor("#C9DCEB").LineHeight(1.4f);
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
                    NumeroCapa(N(d.Total), "computadores analisados", Navy);
                    NumeroCapa(N(d.Hdd), "com disco HDD (lento)", CorHdd);
                    NumeroCapa(N(d.Ssd), "com SSD", CorSsd);
                    NumeroCapa(N(d.Nvme), "com SSD NVMe", CorNvme);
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
                row.RelativeItem().AlignRight().Text($"Situação a {d.DataGeracao.ToString("d 'de' MMMM 'de' yyyy", Pt)}")
                    .FontSize(9).FontColor("#C9DCEB");
            });
        });
    }

    /// <summary>Anel da capa (fundo escuro): % de computadores com disco rápido.</summary>
    private static string AnelCapa(double tamanho, double pct)
    {
        string F(double v) => GraficosSvg.F(v);
        var c = tamanho / 2; var esp = tamanho * 0.1; var r = c - esp / 2 - 1;
        var p = Math.Clamp(pct, 0, 100);
        var a1 = (-90 + 360 * p / 100) * Math.PI / 180;
        var arco = p >= 99.99
            ? $"<circle cx=\"{F(c)}\" cy=\"{F(c)}\" r=\"{F(r)}\" fill=\"none\" stroke=\"{Turquesa}\" stroke-width=\"{F(esp)}\" />"
            : p <= 0 ? ""
            : $"<path d=\"M {F(c)} {F(c - r)} A {F(r)} {F(r)} 0 {(p > 50 ? 1 : 0)} 1 {F(c + r * Math.Cos(a1))} {F(c + r * Math.Sin(a1))}\" fill=\"none\" stroke=\"{Turquesa}\" stroke-width=\"{F(esp)}\" stroke-linecap=\"round\" />";
        var fonte = GraficosSvg.Fonte;
        return $"""
            <svg xmlns="http://www.w3.org/2000/svg" width="{F(tamanho)}" height="{F(tamanho)}">
              <circle cx="{F(c)}" cy="{F(c)}" r="{F(r)}" fill="none" stroke="#FFFFFF" stroke-opacity="0.15" stroke-width="{F(esp)}" />
              {arco}
              <text x="{F(c)}" y="{F(c + tamanho * 0.07)}" font-family="{fonte}" font-size="{F(tamanho * 0.22)}" fill="#FFFFFF" text-anchor="middle" font-weight="bold">{N(p)}%</text>
              <text x="{F(c)}" y="{F(c + tamanho * 0.2)}" font-family="{fonte}" font-size="{F(tamanho * 0.075)}" fill="#9FD3F0" text-anchor="middle">com disco rápido</text>
            </svg>
            """;
    }

    // =========================================================================================
    // Cabeçalho / rodapé
    // =========================================================================================

    private static void ComporCabecalho(IContainer container, RelatorioDiscosDados d, byte[] logoDisia)
    {
        container.PaddingBottom(10).Column(col =>
        {
            col.Item().Row(row =>
            {
                row.RelativeItem().AlignBottom().Text(t =>
                {
                    t.Span("DIAGNÓSTICO DE ARMAZENAMENTO ").FontSize(8).Bold().FontColor(Azul).LetterSpacing(0.08f);
                    t.Span("· HDD vs SSD/NVMe").FontSize(8).Bold().FontColor(Turquesa).LetterSpacing(0.08f);
                });
                row.AutoItem().AlignBottom().PaddingRight(8).Text("Município de Leiria · DISIA").FontSize(7.5f).FontColor(TextoSuave);
                row.ConstantItem(24).Height(24).Image(logoDisia).FitArea();
            });
            col.Item().PaddingTop(5).Height(1.2f).Background(Contorno);
        });
    }

    private static void ComporRodape(IContainer container, RelatorioDiscosDados d)
    {
        container.PaddingTop(8).Row(row =>
        {
            var divisao = string.IsNullOrWhiteSpace(d.Divisao) ? "DISIA" : d.Divisao;
            row.RelativeItem().Text($"{divisao} — Câmara Municipal de Leiria  ·  Situação a {d.DataGeracao.ToString("dd/MM/yyyy", Pt)}")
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

    // =========================================================================================
    // Apresentação e índice
    // =========================================================================================

    private static void ComporApresentacao(ColumnDescriptor col, RelatorioDiscosDados d)
    {
        col.Item().Section(SecApresentacao).PaddingTop(4).Text("Apresentação").FontSize(22).Bold().FontColor(Navy);
        col.Item().PaddingTop(4).PaddingBottom(10).Width(60).Height(3).Background(Turquesa);
        Paragrafo(col,
            "O tipo de disco é hoje o fator que mais pesa na rapidez com que um computador arranca, abre programas e " +
            "instala atualizações. Um computador com disco mecânico (HDD) pode ter um processador e memória razoáveis e, " +
            "ainda assim, ser lento no dia a dia — enquanto o mesmo computador com um SSD se torna perfeitamente utilizável.");
        Paragrafo(col,
            $"Este relatório analisa os {Plural(d.Total, "computador", "computadores")} registados no inventário da aplicação DSM " +
            "(computadores de secretária, mini PC e portáteis, excluindo os abatidos), identifica os que ainda têm discos lentos, " +
            "cruza o tipo de disco com as restantes características de cada equipamento e propõe, para cada um, a intervenção " +
            "mais adequada: upgrade para SSD, upgrade para SSD com aumento de memória, ou substituição.");
        Paragrafo(col,
            "Todos os números, gráficos e textos de análise são gerados automaticamente a partir dos registos do inventário, " +
            "pelo que o relatório pode ser emitido novamente a qualquer momento para acompanhar a evolução do parque.");

        if (d.InventarioEmCurso)
            Destaque(col, "Inventário em curso",
                "O parque informático das escolas ainda não está totalmente inventariado. O registo de cada equipamento está a ser " +
                "feito progressivamente, à medida que se realizam as intervenções nas escolas. Os números deste relatório refletem " +
                "apenas os computadores já registados e serão atualizados à medida que o inventário avança.",
                "#B45309", "#FFFBEB", "!");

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

        Item("Sumário Executivo", SecSumario, "Os números essenciais e as principais conclusões");
        Item("HDD, SSD e NVMe: porque faz diferença", SecTecnologia, "As três tecnologias de disco e o seu impacto no dia a dia das escolas");
        Item("Distribuição por Tipo de Computador", SecTipos, "Secretária, mini PC e portáteis — quem ainda tem discos lentos");
        Item("Correlações com as Características dos Computadores", SecCorrelacoes, "Idade, memória, processador e sistema operativo face ao tipo de disco");
        Item("Distribuição por Agrupamento e Escola", SecTerritorio, "Onde estão os computadores com discos lentos");
        Item("Plano de Upgrade", SecPlano, "Critérios, ações recomendadas e faseamento proposto");
        Item("Lista dos Computadores com HDD", SecLista, "Cada computador a intervencionar, com a ação recomendada");
        Item("Conclusões e Notas Metodológicas", SecConclusoes, "Balanço e forma como os dados foram tratados");
    }

    // =========================================================================================
    // 01 — Sumário executivo
    // =========================================================================================

    private static void ComporSumario(ColumnDescriptor col, RelatorioDiscosDados d)
    {
        AberturaCapitulo(col, SecSumario, Numero(SecSumario), "Sumário Executivo",
            "Os números essenciais sobre o tipo de disco dos computadores do parque escolar e as conclusões que deles resultam.");

        Kpis(col,
            (N(d.Total), "Computadores analisados", "secretária, mini PC e portáteis", Navy),
            (N(d.Hdd), "Com disco HDD (lento)", $"{Pct(d.Hdd, d.ComInformacao)} dos computadores", CorHdd),
            (N(d.Ssd), "Com SSD", $"{Pct(d.Ssd, d.ComInformacao)} dos computadores", CorSsd),
            (N(d.Nvme), "Com SSD NVMe", $"{Pct(d.Nvme, d.ComInformacao)} dos computadores", CorNvme));

        col.Item().PaddingBottom(10).ShowEntire().Row(row =>
        {
            row.RelativeItem(1.55f).Element(c => Painel(c, "Tecnologia de disco dos computadores", p =>
                p.Item().Height(118).Svg(size => GraficosSvg.Donut(size.Width, size.Height, FatiasDisco(d),
                    N(d.ComInformacao), "computadores"))));
            row.ConstantItem(10);
            row.RelativeItem().Element(c => Painel(c, "Computadores com disco rápido", p =>
            {
                var pct = d.ComInformacao == 0 ? 0 : 100.0 * d.Rapidos / d.ComInformacao;
                p.Item().AlignCenter().Width(100).Height(100).Svg(size => GraficosSvg.AnelProgresso(size.Width, pct, CorNvme, "SSD ou NVMe"));
                p.Item().PaddingTop(4).AlignCenter().Text($"{N(d.Rapidos)} de {N(d.ComInformacao)} computadores").FontSize(8).FontColor(TextoSuave);
            }));
        });

        var escolasTexto = d.EscolasComHdd > 0
            ? $", distribuídos por {Plural(d.EscolasComHdd, "escola", "escolas")}" +
              (d.AgrupamentosComHdd > 0 ? $" de {Plural(d.AgrupamentosComHdd, "agrupamento", "agrupamentos")}" : "")
            : "";
        Destaque(col, "Em síntese",
            d.Hdd == 0
                ? $"Todos os {N(d.ComInformacao)} computadores com o tipo de disco registado já têm disco rápido (SSD ou NVMe). " +
                  "Não há, neste momento, computadores a precisar de upgrade de disco."
                : $"{Pct(d.Rapidos, d.ComInformacao)} dos computadores registados já têm disco rápido (SSD ou NVMe). Os restantes " +
                  $"{Plural(d.Hdd, "computador", "computadores")}{escolasTexto} ainda usam discos mecânicos (HDD) e são os " +
                  $"candidatos naturais a upgrade: {N(d.AcoesUpgradeSsd + d.AcoesUpgradeSsdMemoria)} podem ser recuperados com a " +
                  $"troca do disco por um SSD e {N(d.AcoesSubstituicao)} justificam antes a substituição do equipamento.",
            Azul, FundoAzul, "●");

        var conclusoes = new List<string>();
        if (d.Hdd > 0)
        {
            conclusoes.Add(
                $"Upgrade simples: {Plural(d.AcoesUpgradeSsd, "computador tem", "computadores têm")} 8 GB de memória ou mais — " +
                "basta trocar o disco por um SSD para ficarem com um desempenho adequado.");
            conclusoes.Add(
                $"Upgrade com memória: {Plural(d.AcoesUpgradeSsdMemoria, "computador tem", "computadores têm")} 4 GB de memória — " +
                "o SSD deve ser acompanhado de um aumento para 8 GB.");
            conclusoes.Add(
                $"Substituição: {Plural(d.AcoesSubstituicao, "computador tem", "computadores têm")} memória de geração antiga, " +
                "memória insuficiente ou não indicada, ou 10 ou mais anos — o upgrade não compensa e devem entrar no plano de renovação.");
        }
        var hdd = d.Perfis.FirstOrDefault(p => p.Tecnologia == TecnologiaDisco.Hdd);
        var nvme = d.Perfis.FirstOrDefault(p => p.Tecnologia == TecnologiaDisco.Nvme);
        if (hdd?.IdadeMedia != null && nvme?.IdadeMedia != null && nvme.Computadores > 0)
            conclusoes.Add(
                $"Os computadores com HDD têm, em média, {Anos(hdd.IdadeMedia.Value)}, contra {Anos(nvme.IdadeMedia.Value)} dos " +
                "computadores com NVMe — os discos lentos estão concentrados no equipamento mais antigo.");
        var principal = d.Associacoes.FirstOrDefault();
        if (principal != null && principal.V >= 0.1)
            conclusoes.Add(
                $"De todas as características analisadas, a que está mais associada à presença de HDD é a " +
                $"{principal.Caracteristica.ToLower(Pt)} (associação {ForcaAssociacao(principal.V)}).");
        var topoAg = d.PorAgrupamento.FirstOrDefault(a => a.Hdd > 0);
        if (topoAg != null && d.Hdd > 0)
            conclusoes.Add(
                $"O agrupamento {topoAg.Nome} concentra {Plural(topoAg.Hdd, "computador", "computadores")} com HDD " +
                $"({Pct(topoAg.Hdd, d.Hdd)} do total com HDD).");
        if (d.RapidosComPoucaMemoria > 0)
            conclusoes.Add(
                $"Para além dos discos: {Plural(d.RapidosComPoucaMemoria, "computador", "computadores")} com SSD ou NVMe " +
                "têm 4 GB de memória ou menos — depois do disco, a memória é o próximo fator a limitar o desempenho.");
        Lista(col, conclusoes, Turquesa, "Principais conclusões");
    }

    internal static List<(string Rotulo, int Valor, string Cor)> FatiasDisco(RelatorioDiscosDados d)
    {
        var fatias = new List<(string, int, string)>
        {
            ("HDD (lento)", d.Hdd, CorHdd),
            ("SSD", d.Ssd, CorSsd),
            ("SSD NVMe", d.Nvme, CorNvme)
        };
        if (d.SemInformacao > 0) fatias.Add(("Sem informação", d.SemInformacao, CorSemInfo));
        return fatias;
    }

    // =========================================================================================
    // 02 — Tecnologia
    // =========================================================================================

    private static void ComporTecnologia(ColumnDescriptor col, RelatorioDiscosDados d)
    {
        AberturaCapitulo(col, SecTecnologia, Numero(SecTecnologia), "HDD, SSD e NVMe: porque faz diferença",
            "Os três tipos de disco presentes no parque guardam a informação de formas muito diferentes — e essa diferença " +
            "sente-se em cada arranque, em cada programa aberto e em cada atualização instalada.");

        col.Item().PaddingBottom(12).ShowEntire().Row(row =>
        {
            void Cartao(string tipo, string nome, string subtitulo, string descricao, string cor, string velocidade)
            {
                row.RelativeItem().Layers(l =>
                {
                    l.Layer().Svg(size => GraficosSvg.Cartao(size.Width, size.Height, "#FFFFFF", Contorno));
                    l.PrimaryLayer().Padding(10).Column(c =>
                    {
                        c.Item().Height(62).Svg(size => GraficosSvg.IlustracaoDisco(tipo, size.Width, size.Height, cor));
                        c.Item().PaddingTop(6).Text(nome).FontSize(11).Bold().FontColor(cor);
                        c.Item().Text(subtitulo).FontSize(7.5f).Bold().FontColor(Navy);
                        c.Item().PaddingTop(4).Text(descricao).FontSize(8).FontColor(Texto).LineHeight(1.35f);
                        c.Item().PaddingTop(6).Text(velocidade).FontSize(8).Bold().FontColor(cor);
                    });
                });
            }
            Cartao("HDD", "HDD", "Disco mecânico",
                "Pratos magnéticos a girar e uma cabeça de leitura que se desloca fisicamente até aos dados.",
                CorHdd, "≈ 100 – 160 MB/s");
            row.ConstantItem(8);
            Cartao("SSD", "SSD", "Estado sólido (SATA)",
                "Memória flash, sem peças móveis, ligada pela mesma interface SATA usada pelos discos mecânicos.",
                CorSsd, "≈ 500 – 550 MB/s");
            row.ConstantItem(8);
            Cartao("NVMe", "SSD NVMe", "Estado sólido (M.2 PCIe)",
                "Memória flash ligada diretamente ao barramento PCIe da placa principal, sem o limite do SATA.",
                CorNvme, "≈ 2 000 – 7 000 MB/s");
        });

        col.Item().ShowEntire().Column(bloco =>
        {
            Subtitulo(bloco, "Velocidade de leitura indicativa");
            bloco.Item().Height(GraficosSvg.AlturaBarrasHorizontais(3, 24)).Svg(size => GraficosSvg.BarrasHorizontais(size.Width,
                new List<(string, int)> { ("HDD (disco mecânico)", 130), ("SSD SATA", 550), ("SSD NVMe (PCIe 3.0)", 3500) },
                Azul, new[] { CorHdd, CorSsd, CorNvme }, mostrarPercentagem: false, larguraRotulo: 120, alturaLinha: 24,
                formatarValor: v => $"≈ {N(v)} MB/s"));
            Legenda(bloco, "Figura 1 — Leitura sequencial típica de cada tecnologia (valores de referência; variam conforme o modelo). " +
                "Um SSD NVMe PCIe 4.0 pode atingir cerca de 7 000 MB/s.");
        });

        col.Item().ShowEntire().Column(bloco =>
        {
            Subtitulo(bloco, "Comparação das três tecnologias");
            var linhas = new (string Caracteristica, string Hdd, string Ssd, string Nvme)[]
            {
                ("Leitura sequencial", "≈ 100 – 160 MB/s", "≈ 500 – 550 MB/s", "≈ 2 000 – 7 000 MB/s"),
                ("Tempo de acesso", "5 – 10 ms", "≈ 0,1 ms", "< 0,1 ms"),
                ("Acessos aleatórios (IOPS)", "≈ 100 – 200", "dezenas de milhares", "centenas de milhares"),
                ("Peças móveis", "Sim", "Não", "Não"),
                ("Sensibilidade a choques", "Elevada", "Baixa", "Baixa"),
                ("Ruído e consumo", "Mais elevados", "Reduzidos", "Reduzidos"),
            };
            bloco.Item().Table(t =>
            {
                t.ColumnsDefinition(c =>
                {
                    c.RelativeColumn(1.6f);
                    c.RelativeColumn(1.2f);
                    c.RelativeColumn(1.2f);
                    c.RelativeColumn(1.3f);
                });
                t.Header(h =>
                {
                    h.Cell().Element(CelulaCabecalho).Text("Característica").FontSize(7.5f).Bold().FontColor(Colors.White);
                    h.Cell().Element(CelulaCabecalho).AlignCenter().Text("HDD").FontSize(7.5f).Bold().FontColor("#FCA5A5");
                    h.Cell().Element(CelulaCabecalho).AlignCenter().Text("SSD (SATA)").FontSize(7.5f).Bold().FontColor("#93C5FD");
                    h.Cell().Element(CelulaCabecalho).AlignCenter().Text("SSD NVMe").FontSize(7.5f).Bold().FontColor("#5EEAD4");
                });
                for (var i = 0; i < linhas.Length; i++)
                {
                    var l = linhas[i];
                    var n = i;
                    t.Cell().Element(c => CelulaDados(c, n)).Text(l.Caracteristica).FontSize(8).Bold().FontColor(Navy);
                    t.Cell().Element(c => CelulaDados(c, n)).AlignCenter().Text(l.Hdd).FontSize(8);
                    t.Cell().Element(c => CelulaDados(c, n)).AlignCenter().Text(l.Ssd).FontSize(8);
                    t.Cell().Element(c => CelulaDados(c, n)).AlignCenter().Text(l.Nvme).FontSize(8);
                }
            });
            Legenda(bloco, "Tabela 1 — Valores indicativos de referência para cada tecnologia (dependem do modelo concreto de disco).");
        });

        SubtituloComParagrafo(col, "O que isto significa nas escolas",
            "A diferença mais importante não está na velocidade de cópia de ficheiros grandes, mas no tempo de acesso: um sistema " +
            "operativo faz milhares de pequenas leituras e escritas por minuto (arranque, programas, antivírus, atualizações). " +
            "Num disco mecânico cada uma dessas operações espera que o prato gire e que a cabeça de leitura se posicione; num " +
            "SSD a resposta é praticamente imediata. É por isso frequente que um computador com HDD fique com o disco a 100% " +
            "de utilização durante vários minutos após ligar, ou durante as atualizações do Windows — precisamente quando o " +
            "professor precisa de começar a aula.");
        Paragrafo(col,
            "Nos portáteis, que são transportados entre salas e manuseados por alunos, a ausência de peças móveis do SSD torna-o " +
            "também muito mais resistente a quedas e choques do que um disco mecânico.");

        Destaque(col, "O upgrade com maior retorno",
            "Trocar um HDD por um SSD é, habitualmente, a intervenção com maior impacto no desempenho percebido de um computador " +
            "antigo: o arranque e a abertura de programas passam a ser várias vezes mais rápidos, a custo reduzido face à compra " +
            "de um equipamento novo, e o computador continua ao serviço da escola em vez de ser substituído. Por isso, o plano " +
            "de upgrade (capítulo " + Numero(SecPlano).ToString("00") + ") começa pelos computadores em que basta trocar o disco.",
            CorAcaoSsd, "#F0FDF4", "●");
    }

    // =========================================================================================
    // Utilitários de texto
    // =========================================================================================

    internal static string Anos(double v) => v < 1 ? "menos de 1 ano" : $"{N(v, 1)} anos";

    internal static string ForcaAssociacao(double v) => v switch
    {
        < 0.1 => "desprezável",
        < 0.3 => "fraca",
        < 0.5 => "moderada",
        _ => "forte"
    };

    internal static string CorForca(double v) => v switch
    {
        < 0.1 => "#94A3B8",
        < 0.3 => "#60A5FA",
        < 0.5 => AzulMedio,
        _ => Navy
    };
}
