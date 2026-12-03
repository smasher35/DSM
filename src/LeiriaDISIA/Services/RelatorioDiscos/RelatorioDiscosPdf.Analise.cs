using LeiriaDISIA.Services.RelatorioAnual;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using static LeiriaDISIA.Services.RelatorioAnual.RelatorioAnualPdf;

namespace LeiriaDISIA.Services.RelatorioDiscos;

public static partial class RelatorioDiscosPdf
{
    private static readonly (string Nome, string Cor)[] SeriesDisco =
        { ("HDD", CorHdd), ("SSD", CorSsd), ("SSD NVMe", CorNvme), ("Sem informação", CorSemInfo) };

    /// <summary>Barras a 100% (HDD/SSD/NVMe[/sem informação]) para uma distribuição.</summary>
    private static void GraficoDistribuicao(ColumnDescriptor col, IReadOnlyList<LinhaDiscos> linhas, double larguraRotulo = 150)
    {
        var comSemInfo = linhas.Any(l => l.SemInformacao > 0);
        var series = comSemInfo ? SeriesDisco : SeriesDisco.Take(3).ToArray();
        var dados = linhas.Select(l => (l.Nome, (IReadOnlyList<int>)(comSemInfo
            ? new[] { l.Hdd, l.Ssd, l.Nvme, l.SemInformacao }
            : new[] { l.Hdd, l.Ssd, l.Nvme }))).ToList();
        col.Item().Height(GraficosSvg.AlturaBarras100(dados.Count))
            .Svg(size => GraficosSvg.Barras100(size.Width, dados, series, larguraRotulo));
    }

    /// <summary>Leitura automática de uma distribuição: onde a proporção de HDD é maior e menor.</summary>
    private static string LeituraDistribuicao(IReadOnlyList<LinhaDiscos> linhas, string artigo)
    {
        var validas = linhas.Where(l => l.ComInformacao > 0 && !EhCategoriaIndefinida(l.Nome)).ToList();
        if (validas.Count < 2) return "";
        if (validas.All(l => l.Hdd == 0)) return "Não há discos HDD em nenhuma das categorias com informação.";

        // Categorias com poucos computadores (ex.: 1 de 2) dariam percentagens enganadoras:
        // para destacar máximos e mínimos usam-se só as categorias com pelo menos 5 computadores.
        var representativas = validas.Where(l => l.ComInformacao >= 5).ToList();
        if (representativas.Count < 2) representativas = validas;

        var maior = representativas.OrderByDescending(l => l.PctHdd).ThenByDescending(l => l.Hdd).First();
        var menor = representativas.OrderBy(l => l.PctHdd).ThenByDescending(l => l.ComInformacao).First();
        var semHdd = validas.Where(l => l.Hdd == 0).Select(l => $"«{l.Nome}»").ToList();

        var texto = $"A proporção de discos HDD é mais elevada {artigo} «{maior.Nome}» — {N(maior.PctHdd)}% " +
                    $"({N(maior.Hdd)} de {N(maior.ComInformacao)})";
        if (menor.Hdd > 0)
            texto += $" — e mais baixa {artigo} «{menor.Nome}» ({N(menor.PctHdd)}%).";
        else
            texto += ".";
        if (semHdd.Count > 0 && semHdd.Count < validas.Count)
            texto += semHdd.Count == 1
                ? $" Não há nenhum HDD {artigo} {semHdd[0]}."
                : $" Não há nenhum HDD nas categorias {JuntarComE(semHdd)}.";
        var pequenas = validas.Where(l => l.ComInformacao < 5 && l.Hdd > 0 && !representativas.Contains(l)).ToList();
        if (pequenas.Count > 0)
            texto += $" {(pequenas.Count == 1 ? "A categoria" : "As categorias")} " +
                     JuntarComE(pequenas.Select(l => $"«{l.Nome}» ({N(l.Hdd)} de {N(l.ComInformacao)})").ToList()) +
                     $" {(pequenas.Count == 1 ? "tem" : "têm")} poucos computadores para tirar conclusões.";
        return texto;
    }

    private static bool EhCategoriaIndefinida(string nome) =>
        nome.StartsWith("Não ", StringComparison.Ordinal) || nome == "Sem data" || nome.StartsWith("Outro", StringComparison.Ordinal)
        || nome == "Sem informação";

    private static string JuntarComE(IReadOnlyList<string> itens) =>
        itens.Count <= 1 ? string.Concat(itens) : string.Join(", ", itens.Take(itens.Count - 1)) + " e " + itens[^1];

    private static void TabelaDistribuicao(ColumnDescriptor col, IReadOnlyList<LinhaDiscos> linhas, string titulo)
    {
        col.Item().Table(t =>
        {
            t.ColumnsDefinition(c =>
            {
                c.RelativeColumn(2.6f);
                c.RelativeColumn(1);
                c.RelativeColumn(1);
                c.RelativeColumn(1);
                c.RelativeColumn(1);
                c.RelativeColumn(1.4f);
            });
            t.Header(h =>
            {
                h.Cell().Element(CelulaCabecalho).Text(titulo).FontSize(7.5f).Bold().FontColor(Colors.White);
                foreach (var cab in new[] { "HDD", "SSD", "NVMe", "Total", "Disco rápido" })
                    h.Cell().Element(CelulaCabecalho).AlignCenter().Text(cab).FontSize(7.5f).Bold().FontColor(Colors.White);
            });
            for (var i = 0; i < linhas.Count; i++)
            {
                var l = linhas[i];
                var n = i;
                t.Cell().Element(c => CelulaDados(c, n)).Text(l.Nome).FontSize(8).Bold().FontColor(Navy);
                t.Cell().Element(c => CelulaDados(c, n)).AlignCenter().Text(N(l.Hdd)).FontSize(8).Bold().FontColor(l.Hdd > 0 ? CorHdd : TextoSuave);
                t.Cell().Element(c => CelulaDados(c, n)).AlignCenter().Text(N(l.Ssd)).FontSize(8);
                t.Cell().Element(c => CelulaDados(c, n)).AlignCenter().Text(N(l.Nvme)).FontSize(8);
                t.Cell().Element(c => CelulaDados(c, n)).AlignCenter().Text(N(l.Total)).FontSize(8).Bold();
                t.Cell().Element(c => CelulaDados(c, n)).AlignCenter().Text(Pct(l.Ssd + l.Nvme, l.ComInformacao)).FontSize(8).Bold()
                    .FontColor(l.Hdd == 0 ? Verde : CorNvme);
            }
            var tot = linhas.Count;
            t.Cell().Element(c => CelulaTotal(c)).Text("Total").FontSize(8).Bold().FontColor(Navy);
            t.Cell().Element(c => CelulaTotal(c)).AlignCenter().Text(N(linhas.Sum(l => l.Hdd))).FontSize(8).Bold().FontColor(CorHdd);
            t.Cell().Element(c => CelulaTotal(c)).AlignCenter().Text(N(linhas.Sum(l => l.Ssd))).FontSize(8).Bold();
            t.Cell().Element(c => CelulaTotal(c)).AlignCenter().Text(N(linhas.Sum(l => l.Nvme))).FontSize(8).Bold();
            t.Cell().Element(c => CelulaTotal(c)).AlignCenter().Text(N(linhas.Sum(l => l.Total))).FontSize(8).Bold();
            t.Cell().Element(c => CelulaTotal(c)).AlignCenter()
                .Text(Pct(linhas.Sum(l => l.Ssd + l.Nvme), linhas.Sum(l => l.ComInformacao))).FontSize(8).Bold().FontColor(CorNvme);
        });
    }

    private static IContainer CelulaTotal(IContainer c) =>
        c.Background(FundoAzul).BorderTop(1).BorderColor(Azul).PaddingVertical(4).PaddingHorizontal(6);

    // =========================================================================================
    // 03 — Tipos de computador
    // =========================================================================================

    private static void ComporTipos(ColumnDescriptor col, RelatorioDiscosDados d)
    {
        AberturaCapitulo(col, SecTipos, Numero(SecTipos), "Distribuição por Tipo de Computador",
            "Como se distribuem as três tecnologias de disco pelos computadores de secretária, mini PC e portáteis.");

        col.Item().ShowEntire().Column(bloco =>
        {
            Subtitulo(bloco, "Tecnologia de disco por tipo de computador");
            GraficoDistribuicao(bloco, d.PorTipo, 140);
            Legenda(bloco, "Figura 2 — Percentagem de computadores com HDD, SSD e NVMe em cada tipo de computador (à direita, o nº de computadores).");
        });

        col.Item().ShowEntire().Column(bloco =>
        {
            TabelaDistribuicao(bloco, d.PorTipo, "Tipo de computador");
            Legenda(bloco, "Tabela 2 — Computadores por tipo e tecnologia de disco. «Disco rápido» = SSD + NVMe.");
        });

        var frases = new List<string>();
        foreach (var l in d.PorTipo.Where(l => l.ComInformacao > 0))
        {
            var nome = l.Nome switch
            {
                "Computador de Secretária" => "computadores de secretária",
                "Portátil" => "portáteis",
                "Mini PC" => "mini PC",
                "Servidor" => "servidores",
                _ => "restantes computadores"
            };
            frases.Add(l.Hdd == 0
                ? $"Todos os {N(l.ComInformacao)} {nome} já têm disco rápido{(l.Nvme == l.ComInformacao ? " (NVMe)" : "")}."
                : $"Nos {nome}, {Plural(l.Hdd, "ainda tem", "ainda têm")} HDD — {N(l.PctHdd)}% de {N(l.ComInformacao)}.");
        }
        Paragrafo(col, string.Join(" ", frases));

        var hdd = d.Perfis.FirstOrDefault(p => p.Tecnologia == TecnologiaDisco.Hdd);
        var ssd = d.Perfis.FirstOrDefault(p => p.Tecnologia == TecnologiaDisco.Ssd);
        if (hdd?.CapacidadeMedianaGB != null && ssd?.CapacidadeMedianaGB != null && d.Hdd > 0)
            SubtituloComParagrafo(col, "E a capacidade?",
                $"Os HDD instalados têm, em mediana, {N(hdd.CapacidadeMedianaGB.Value)} GB, enquanto os SSD têm " +
                $"{N(ssd.CapacidadeMedianaGB.Value)} GB. A maior capacidade dos discos mecânicos raramente é necessária num " +
                "computador escolar, em que os documentos ficam sobretudo na cloud ou em pens: um SSD de 240 a 256 GB é, em regra, " +
                "suficiente. Antes de cada troca convém, ainda assim, confirmar o espaço efetivamente ocupado e, se necessário, " +
                "optar por um SSD de 480 a 512 GB.");
    }

    // =========================================================================================
    // 04 — Correlações
    // =========================================================================================

    private static void ComporCorrelacoes(ColumnDescriptor col, RelatorioDiscosDados d)
    {
        AberturaCapitulo(col, SecCorrelacoes, Numero(SecCorrelacoes), "Correlações com as Características dos Computadores",
            "O tipo de disco não aparece isolado: cruza-se com a idade do computador, a memória, o processador e o sistema " +
            "operativo. Este capítulo mostra essas relações, para perceber que computadores têm discos lentos e porquê.");

        // ---- Perfil médio por tecnologia ----
        col.Item().ShowEntire().Column(bloco =>
        {
            Subtitulo(bloco, "Perfil médio dos computadores de cada tecnologia");
            bloco.Item().PaddingBottom(6).Row(row =>
            {
                var primeiro = true;
                foreach (var p in d.Perfis)
                {
                    if (!primeiro) row.ConstantItem(8);
                    primeiro = false;
                    var cor = p.Tecnologia == TecnologiaDisco.Hdd ? CorHdd
                        : p.Tecnologia == TecnologiaDisco.Ssd ? CorSsd : CorNvme;
                    row.RelativeItem().Layers(l =>
                    {
                        l.Layer().Svg(size => GraficosSvg.Cartao(size.Width, size.Height, "#FFFFFF", Contorno, cor));
                        l.PrimaryLayer().PaddingLeft(13).PaddingRight(10).PaddingVertical(9).Column(c =>
                        {
                            c.Item().Row(r =>
                            {
                                r.RelativeItem().Text(p.Tecnologia == TecnologiaDisco.Nvme ? "SSD NVMe" : p.Tecnologia)
                                    .FontSize(13).Bold().FontColor(cor);
                                r.AutoItem().AlignBottom().Text(Plural(p.Computadores, "computador", "computadores")).FontSize(7.5f).FontColor(TextoSuave);
                            });
                            c.Item().PaddingTop(4).PaddingBottom(4).Height(0.6f).Background(Contorno);
                            void Linha(string rotulo, string valor)
                            {
                                c.Item().PaddingVertical(1.5f).Row(r =>
                                {
                                    r.RelativeItem().Text(rotulo).FontSize(7.8f).FontColor(TextoSuave);
                                    r.AutoItem().Text(valor).FontSize(8).Bold().FontColor(Navy);
                                });
                            }
                            Linha("Idade média", p.IdadeMedia == null ? "—" : Anos(p.IdadeMedia.Value));
                            Linha("Memória média", p.MemoriaMedia == null ? "—" : $"{N(p.MemoriaMedia.Value, 1)} GB");
                            Linha("Com 4 GB ou menos", $"{N(p.PctAte4GB)}%");
                            Linha("Processador de entrada", $"{N(p.PctGamaEntrada)}%");
                            Linha("Com Windows 11", $"{N(p.PctWindows11)}%");
                            Linha("Capacidade (mediana)", p.CapacidadeMedianaGB == null ? "—" : $"{N(p.CapacidadeMedianaGB.Value)} GB");
                        });
                    });
                }
            });
            Legenda(bloco, "Figura 3 — Características médias dos computadores de cada tecnologia de disco. «Processador de entrada»: Celeron ou Pentium.");
        });
        Paragrafo(col, TextoPerfis(d));

        // ---- Força da associação ----
        if (d.Associacoes.Count > 0)
        {
            col.Item().ShowEntire().Column(bloco =>
            {
                Subtitulo(bloco, "Que características andam mais associadas aos discos HDD?");
                Paragrafo(bloco,
                    "Para comparar todas as características na mesma escala, calculou-se para cada uma a força da associação " +
                    "estatística com o facto de o computador ter HDD (coeficiente V de Cramér, de 0 — sem relação — a 1 — relação " +
                    "total). Valores abaixo de 0,1 indicam uma associação desprezável, de 0,1 a 0,3 fraca, de 0,3 a 0,5 moderada " +
                    "e acima de 0,5 forte.");
                var itens = d.Associacoes.Select(a => (a.Caracteristica, (int)Math.Round(a.V * 100))).ToList();
                var cores = d.Associacoes.Select(a => CorForca(a.V)).ToList();
                bloco.Item().Height(GraficosSvg.AlturaBarrasHorizontais(itens.Count, 22)).Svg(size =>
                    GraficosSvg.BarrasHorizontais(size.Width, itens, Azul, cores, mostrarPercentagem: false,
                        larguraRotulo: 140, alturaLinha: 22,
                        formatarValor: v => $"{N(v / 100.0, 2)}  ·  {ForcaAssociacao(v / 100.0)}"));
                Legenda(bloco, "Figura 4 — Força da associação entre cada característica e a presença de disco HDD (V de Cramér). " +
                    "Categorias «não indicado» excluídas do cálculo.");
            });
            Paragrafo(col, TextoAssociacoes(d));
        }

        // ---- Dispersão ano × memória ----
        if (d.Pontos.Count >= 5)
        {
            col.Item().ShowEntire().Column(bloco =>
            {
                Subtitulo(bloco, "Ano de aquisição, memória e tipo de disco");
                var xMin = Math.Floor(d.Pontos.Min(p => p.Ano)) - 0.5;
                var xMax = Math.Max(Math.Ceiling(d.Pontos.Max(p => p.Ano)) + 0.5, xMin + 4);
                var marcas = d.Pontos.Select(p => (double)p.MemoriaGB).Distinct().OrderBy(v => v).ToList();
                var pontos = d.Pontos.Select(p => (p.Ano, (double)p.MemoriaGB,
                    p.Disco == TecnologiaDisco.Hdd ? CorHdd : p.Disco == TecnologiaDisco.Ssd ? CorSsd : CorNvme)).ToList();
                bloco.Item().Height(190).Svg(size => GraficosSvg.Dispersao(size.Width, size.Height, pontos, xMin, xMax, marcas,
                    "Memória RAM", "Ano de aquisição",
                    new[] { ("HDD", CorHdd), ("SSD", CorSsd), ("SSD NVMe", CorNvme) }, v => $"{N(v)} GB"));
                Legenda(bloco, $"Figura 5 — Cada ponto é um computador ({N(d.Pontos.Count)} com data de aquisição e memória registadas), " +
                    "posicionado pelo ano de aquisição e pela memória; a cor indica o tipo de disco.");
            });
            Paragrafo(col, TextoDispersao(d));
        }

        // ---- Distribuições ----
        void Seccao(string titulo, IReadOnlyList<LinhaDiscos> linhas, string artigo, string figura, string extra)
        {
            if (linhas.Count == 0) return;
            col.Item().ShowEntire().Column(bloco =>
            {
                Subtitulo(bloco, titulo);
                GraficoDistribuicao(bloco, linhas);
                Legenda(bloco, figura);
            });
            var texto = (LeituraDistribuicao(linhas, artigo) + " " + extra).Trim();
            if (texto.Length > 0) Paragrafo(col, texto);
        }

        Seccao("Idade do computador", d.PorIdade, "na faixa", "Figura 6 — Tecnologia de disco por idade do computador (desde a data de aquisição).",
            TextoIdade(d));
        Seccao("Quantidade de memória RAM", d.PorMemoria, "na faixa", "Figura 7 — Tecnologia de disco por quantidade de memória.",
            d.RapidosComPoucaMemoria > 0
                ? $"Note-se que {Plural(d.RapidosComPoucaMemoria, "computador", "computadores")} com SSD ou NVMe têm 4 GB de memória " +
                  "ou menos: nesses casos o disco já não é o problema, mas a memória pode sê-lo."
                : "");
        Seccao("Geração da memória", d.PorGeracaoMemoria, "na geração", "Figura 8 — Tecnologia de disco por geração da memória (DDR2 a DDR5).",
            "A geração da memória é um bom indicador da época da placa principal: DDR2 e DDR3 correspondem a computadores com " +
            "mais de uma década de conceção, DDR4 e DDR5 a equipamento mais recente.");
        Seccao("Sistema operativo", d.PorSistemaOperativo, "em", "Figura 9 — Tecnologia de disco por sistema operativo.",
            TextoSistemaOperativo(d));
        Seccao("Gama do processador", d.PorProcessador, "na gama", "Figura 10 — Tecnologia de disco por gama do processador.", "");
    }

    private static string TextoPerfis(RelatorioDiscosDados d)
    {
        var hdd = d.Perfis.FirstOrDefault(p => p.Tecnologia == TecnologiaDisco.Hdd && p.Computadores > 0);
        var ssd = d.Perfis.FirstOrDefault(p => p.Tecnologia == TecnologiaDisco.Ssd && p.Computadores > 0);
        var nvme = d.Perfis.FirstOrDefault(p => p.Tecnologia == TecnologiaDisco.Nvme && p.Computadores > 0);
        var frases = new List<string>();
        if (nvme?.IdadeMedia != null)
            frases.Add($"Os computadores com NVMe são o equipamento mais recente do parque ({Anos(nvme.IdadeMedia.Value)} em média" +
                       (nvme.MemoriaMedia != null ? $", com {N(nvme.MemoriaMedia.Value, 0)} GB de memória" : "") +
                       (nvme.PctWindows11 >= 50 ? $" e {N(nvme.PctWindows11)}% já com Windows 11" : "") + ").");
        if (hdd?.IdadeMedia != null && ssd?.IdadeMedia != null)
        {
            var difIdade = Math.Abs(hdd.IdadeMedia.Value - ssd.IdadeMedia.Value);
            var difRam = hdd.MemoriaMedia != null && ssd.MemoriaMedia != null ? Math.Abs(hdd.MemoriaMedia.Value - ssd.MemoriaMedia.Value) : 99;
            if (difIdade <= 2 && difRam <= 2)
                frases.Add($"Já os computadores com HDD ({Anos(hdd.IdadeMedia.Value)}) e com SSD ({Anos(ssd.IdadeMedia.Value)}) " +
                           "têm um perfil muito semelhante — idade, memória e processadores da mesma geração. Isto mostra que " +
                           "equipamento idêntico ao que ainda tem HDD já funciona hoje com SSD no parque: o upgrade é viável e " +
                           "é a forma mais direta de nivelar o desempenho destes computadores.");
            else
                frases.Add($"Os computadores com HDD têm, em média, {Anos(hdd.IdadeMedia.Value)}, contra {Anos(ssd.IdadeMedia.Value)} " +
                           "dos computadores com SSD.");
        }
        if (hdd != null && hdd.PctAte4GB >= 50)
            frases.Add($"Entre os computadores com HDD, {N(hdd.PctAte4GB)}% têm 4 GB de memória ou menos — muitos vão precisar de " +
                       "memória adicional para além do SSD.");
        return string.Join(" ", frases);
    }

    private static string TextoAssociacoes(RelatorioDiscosDados d)
    {
        var a = d.Associacoes;
        if (a.Count == 0) return "";
        var topo = a[0];
        var texto = $"A característica mais associada aos discos HDD é a {topo.Caracteristica.ToLower(Pt)} " +
                    $"(V = {N(topo.V, 2)}, associação {ForcaAssociacao(topo.V)})";
        if (a.Count > 1)
            texto += $", seguida da {a[1].Caracteristica.ToLower(Pt)} ({N(a[1].V, 2)})";
        texto += ". ";
        var fraca = a.LastOrDefault();
        if (fraca != null && fraca != topo)
            texto += $"No extremo oposto, a {fraca.Caracteristica.ToLower(Pt)} é a que menos diferencia os computadores com HDD " +
                     $"({N(fraca.V, 2)}). ";
        texto += "Uma associação não significa causa: indica apenas que, no parque atual, os discos lentos aparecem sobretudo " +
                 "em computadores com determinadas características — informação útil para localizar o equipamento a rever.";
        return texto;
    }

    private static string TextoDispersao(RelatorioDiscosDados d)
    {
        var hdd = d.Pontos.Where(p => p.Disco == TecnologiaDisco.Hdd).ToList();
        var rapidos = d.Pontos.Where(p => p.Disco != TecnologiaDisco.Hdd).ToList();
        if (hdd.Count == 0) return "Nenhum dos computadores representados tem HDD.";
        var anoMaxHdd = (int)Math.Floor(hdd.Max(p => p.Ano));
        var texto = $"Todos os computadores com HDD representados foram adquiridos até {anoMaxHdd}";
        var hddAte4 = hdd.Count(p => p.MemoriaGB <= 4);
        texto += hddAte4 > 0 ? $", e {N(hddAte4)} dos {N(hdd.Count)} têm 4 GB de memória ou menos. " : ". ";
        var recentes = rapidos.Count(p => p.Ano >= anoMaxHdd + 1);
        if (recentes > 0)
            texto += $"Os {N(recentes)} computadores adquiridos depois disso têm todos disco rápido, o que confirma que o problema " +
                     "dos discos lentos está circunscrito ao equipamento antigo e não volta a surgir nas aquisições recentes. ";
        var antigosRapidos = rapidos.Count(p => p.Ano < anoMaxHdd + 1);
        if (antigosRapidos > 0)
            texto += $"No mesmo período em que foram adquiridos os HDD, há {N(antigosRapidos)} computadores que já têm SSD — " +
                     "equipamento da mesma época que já beneficia de disco rápido.";
        return texto.Trim();
    }

    private static string TextoIdade(RelatorioDiscosDados d)
    {
        var semData = d.PorIdade.FirstOrDefault(l => l.Nome == "Sem data");
        return semData is { Total: > 0 }
            ? $"{Plural(semData.Total, "computador não tem", "computadores não têm")} data de aquisição registada " +
              $"({N(semData.Hdd)} dos quais com HDD); completar este campo no inventário melhora a precisão desta análise."
            : "";
    }

    private static string TextoSistemaOperativo(RelatorioDiscosDados d)
    {
        var w10 = d.PorSistemaOperativo.FirstOrDefault(l => l.Nome == "Windows 10");
        if (w10 == null || w10.Hdd == 0) return "";
        return $"Dos {N(w10.Total)} computadores com Windows 10, {N(w10.Hdd)} têm HDD. O Windows 10 deixou de ter suporte geral " +
               "da Microsoft em outubro de 2025; ao planear a troca do disco, convém avaliar ao mesmo tempo o sistema operativo, " +
               "tendo presente que parte destes computadores poderá não cumprir os requisitos de hardware do Windows 11.";
    }

    // =========================================================================================
    // 05 — Território
    // =========================================================================================

    private static void ComporTerritorio(ColumnDescriptor col, RelatorioDiscosDados d)
    {
        AberturaCapitulo(col, SecTerritorio, Numero(SecTerritorio), "Distribuição por Agrupamento e Escola",
            "Onde estão os computadores com discos lentos — informação essencial para planear as deslocações e agrupar as " +
            "intervenções por escola.");

        if (d.PorAgrupamento.Count > 0)
        {
            col.Item().ShowEntire().Column(bloco =>
            {
                Subtitulo(bloco, "Tecnologia de disco por agrupamento");
                GraficoDistribuicao(bloco, d.PorAgrupamento, 110);
                Legenda(bloco, "Figura 11 — Percentagem de computadores com HDD, SSD e NVMe em cada agrupamento, ordenados pelo nº de HDD.");
            });

            var comHdd = d.PorAgrupamento.Where(a => a.Hdd > 0).ToList();
            var semHdd = d.PorAgrupamento.Where(a => a.Hdd == 0 && a.ComInformacao > 0).Select(a => a.Nome).ToList();
            var texto = comHdd.Count == 0
                ? "Nenhum agrupamento tem computadores com HDD."
                : $"Os computadores com HDD estão em {Plural(comHdd.Count, "agrupamento", "agrupamentos")}. " +
                  string.Join(" ", comHdd.Take(3).Select(a =>
                      $"{a.Nome}: {Plural(a.Hdd, "computador", "computadores")} com HDD ({N(a.PctHdd)}% dos seus computadores registados)."));
            if (semHdd.Count > 0)
                texto += $" Já {(semHdd.Count == 1 ? "o agrupamento" : "os agrupamentos")} {JuntarComE(semHdd)} " +
                         $"{(semHdd.Count == 1 ? "tem" : "têm")} todos os computadores registados com disco rápido.";
            Paragrafo(col, texto);
        }

        if (d.EscolasHdd.Count == 0) return;

        col.Item().ShowEntire().Column(bloco =>
        {
            Subtitulo(bloco, "Escolas com computadores com HDD");
            Paragrafo(bloco,
                $"{Plural(d.EscolasHdd.Count, "escola tem", "escolas têm")} pelo menos um computador com HDD. A tabela ordena-as " +
                "pelo nº de computadores com disco lento; a barra mostra a proporção que representam no total de computadores " +
                "registados na escola.");
        });

        col.Item().Table(t =>
        {
            t.ColumnsDefinition(c =>
            {
                c.ConstantColumn(22);
                c.RelativeColumn(3.4f);
                c.RelativeColumn(1f);
                c.RelativeColumn(0.9f);
                c.RelativeColumn(0.7f);
                c.RelativeColumn(1.8f);
            });
            t.Header(h =>
            {
                foreach (var (cab, centro) in new[] { ("#", true), ("Escola", false), ("Agrup.", true), ("Comput.", true), ("HDD", true), ("Proporção com HDD", false) })
                {
                    var cell = h.Cell().Element(CelulaCabecalho);
                    (centro ? cell.AlignCenter() : cell).Text(cab).FontSize(7.5f).Bold().FontColor(Colors.White);
                }
            });
            for (var i = 0; i < d.EscolasHdd.Count; i++)
            {
                var e = d.EscolasHdd[i];
                var n = i;
                var pct = e.Computadores == 0 ? 0 : 100.0 * e.Hdd / e.Computadores;
                t.Cell().Element(c => CelulaDados(c, n)).AlignCenter().Text((i + 1).ToString()).FontSize(7.5f).FontColor(TextoSuave);
                t.Cell().Element(c => CelulaDados(c, n)).Text(e.Escola).FontSize(8).FontColor(Navy);
                t.Cell().Element(c => CelulaDados(c, n)).AlignCenter().Text(e.Agrupamento).FontSize(7.5f).Bold().FontColor(Azul);
                t.Cell().Element(c => CelulaDados(c, n)).AlignCenter().Text(N(e.Computadores)).FontSize(8);
                t.Cell().Element(c => CelulaDados(c, n)).AlignCenter().Text(N(e.Hdd)).FontSize(8).Bold().FontColor(CorHdd);
                t.Cell().Element(c => CelulaDados(c, n)).AlignMiddle().Row(r =>
                {
                    r.RelativeItem().AlignMiddle().Height(7).Svg(size => GraficosSvg.BarraSimples(size.Width, size.Height, pct, CorHdd));
                    r.ConstantItem(32).AlignRight().Text($"{N(pct)}%").FontSize(7.5f).Bold().FontColor(pct >= 50 ? CorHdd : Texto);
                });
            }
        });
        Legenda(col, "Tabela 3 — Escolas com computadores com HDD («Comput.»: total de computadores registados na escola).");

        var totalmente = d.EscolasHdd.Where(e => e.Hdd == e.Computadores).Select(e => e.Escola).ToList();
        if (totalmente.Count > 0)
            Destaque(col, "Escolas sem nenhum computador com disco rápido",
                (totalmente.Count == 1 ? "Na escola " : "Nas escolas ") + JuntarComE(totalmente) +
                ", todos os computadores registados têm HDD. São as escolas onde o upgrade terá um efeito mais visível " +
                "para quem lá trabalha.",
                CorHdd, "#FEF2F2", "!");
    }

    // =========================================================================================
    // 06 — Plano de upgrade
    // =========================================================================================

    private static void ComporPlano(ColumnDescriptor col, RelatorioDiscosDados d)
    {
        AberturaCapitulo(col, SecPlano, Numero(SecPlano), "Plano de Upgrade",
            "Para cada computador com HDD foi definida automaticamente a intervenção mais adequada, com base na memória, na " +
            "geração da memória e na idade do equipamento.");

        if (d.Hdd == 0)
        {
            SemRegistos(col, "Não há computadores com HDD — não é necessário nenhum upgrade de disco.");
            return;
        }

        Lista(col, new[]
        {
            "Upgrade para SSD — computadores com 8 GB de memória ou mais, com menos de 10 anos e memória DDR3 ou mais recente: " +
            "o disco é o único fator a limitar o desempenho. Basta a troca do HDD por um SSD.",
            "Upgrade para SSD + memória — computadores com 4 GB de memória (e restantes condições acima): o SSD resolve a lentidão " +
            "do disco, mas 4 GB já são pouco para um sistema operativo atual, pelo que se recomenda o aumento para 8 GB.",
            "Substituição — computadores com memória DDR2, com menos de 4 GB ou sem memória registada, ou com 10 ou mais anos: " +
            "o investimento num SSD não compensa, porque o resto do equipamento continuará a limitar o desempenho."
        }, Turquesa, "Critérios utilizados");

        Kpis(col,
            (N(d.AcoesUpgradeSsd), "Upgrade para SSD", Pct(d.AcoesUpgradeSsd, d.Hdd) + " dos computadores com HDD", CorAcaoSsd),
            (N(d.AcoesUpgradeSsdMemoria), "SSD + memória (8 GB)", Pct(d.AcoesUpgradeSsdMemoria, d.Hdd) + " dos computadores com HDD", CorAcaoSsdMemoria),
            (N(d.AcoesSubstituicao), "Substituição", Pct(d.AcoesSubstituicao, d.Hdd) + " dos computadores com HDD", CorAcaoSubstituicao));

        col.Item().PaddingBottom(10).ShowEntire().Row(row =>
        {
            row.RelativeItem(1.4f).Element(c => Painel(c, "Ação recomendada para os computadores com HDD", p =>
                p.Item().Height(112).Svg(size => GraficosSvg.Donut(size.Width, size.Height, new List<(string, int, string)>
                {
                    ("Upgrade para SSD", d.AcoesUpgradeSsd, CorAcaoSsd),
                    ("SSD + memória", d.AcoesUpgradeSsdMemoria, CorAcaoSsdMemoria),
                    ("Substituição", d.AcoesSubstituicao, CorAcaoSubstituicao)
                }, N(d.Hdd), "com HDD"))));
            row.ConstantItem(10);
            row.RelativeItem().Element(c => Painel(c, "Resultado esperado após os upgrades", p =>
            {
                var aposUpgrade = d.Rapidos + d.AcoesUpgradeSsd + d.AcoesUpgradeSsdMemoria;
                var pct = d.ComInformacao == 0 ? 0 : 100.0 * aposUpgrade / d.ComInformacao;
                p.Item().AlignCenter().Width(92).Height(92).Svg(size => GraficosSvg.AnelProgresso(size.Width, pct, CorAcaoSsd, "disco rápido"));
                p.Item().PaddingTop(4).AlignCenter().Text($"de {Pct(d.Rapidos, d.ComInformacao)} para {N(pct)}% do parque")
                    .FontSize(8).Bold().FontColor(Navy);
            }));
        });

        var escolasUpgrade = d.ComputadoresHdd.Where(c => c.Acao != AcaoRecomendada.Substituicao).Select(c => c.Escola).Distinct().Count();
        var fases = new List<string>();
        if (d.AcoesUpgradeSsd > 0)
            fases.Add($"Fase 1 — Troca do disco por SSD em {Plural(d.AcoesUpgradeSsd, "computador", "computadores")} com 8 GB ou mais. " +
                      "É a intervenção mais rápida (clonagem do disco ou reinstalação do sistema) e a de maior retorno imediato.");
        if (d.AcoesUpgradeSsdMemoria > 0)
            fases.Add($"Fase {(d.AcoesUpgradeSsd > 0 ? 2 : 1)} — SSD e aumento de memória para 8 GB em " +
                      $"{Plural(d.AcoesUpgradeSsdMemoria, "computador", "computadores")}, confirmando antes o tipo de memória " +
                      "suportado por cada modelo (a geração indicada na lista do capítulo seguinte).");
        if (d.AcoesSubstituicao > 0)
            fases.Add($"Substituição — {Plural(d.AcoesSubstituicao, "computador", "computadores")} a incluir no próximo plano de " +
                      "renovação de equipamento, sem investimento em componentes até lá.");
        if (escolasUpgrade > 0)
            fases.Add($"Logística — os upgrades concentram-se em {Plural(escolasUpgrade, "escola", "escolas")}: agrupando os " +
                      "computadores por escola e aproveitando as deslocações já previstas para outras intervenções, o trabalho " +
                      "no terreno é reduzido ao mínimo.");
        Lista(col, fases, AzulMedio, "Faseamento proposto");

        if (d.RapidosComPoucaMemoria > 0)
            Destaque(col, "Para além dos discos: a memória",
                $"Há {Plural(d.RapidosComPoucaMemoria, "computador", "computadores")} que já têm SSD ou NVMe mas apenas 4 GB de " +
                "memória ou menos. Não fazem parte deste plano de discos, mas são os candidatos naturais a um futuro aumento de " +
                "memória, que completa o efeito do disco rápido.",
                CorAcaoSsdMemoria, "#FFFBEB", "●");
    }

    // =========================================================================================
    // 07 — Lista detalhada
    // =========================================================================================

    private static void ComporLista(ColumnDescriptor col, RelatorioDiscosDados d)
    {
        AberturaCapitulo(col, SecLista, Numero(SecLista), "Lista dos Computadores com HDD",
            "Todos os computadores com disco mecânico, agrupados pela ação recomendada e ordenados por agrupamento e escola — " +
            "pronta a usar como lista de trabalho.");

        if (d.ComputadoresHdd.Count == 0)
        {
            SemRegistos(col, "Não há computadores com HDD registados.");
            return;
        }

        foreach (var (acao, titulo, cor) in new[]
                 {
                     (AcaoRecomendada.UpgradeSsd, "Upgrade para SSD", CorAcaoSsd),
                     (AcaoRecomendada.UpgradeSsdMemoria, "Upgrade para SSD + memória", CorAcaoSsdMemoria),
                     (AcaoRecomendada.Substituicao, "Substituição recomendada", CorAcaoSubstituicao)
                 })
        {
            var lista = d.ComputadoresHdd.Where(c => c.Acao == acao).ToList();
            if (lista.Count == 0) continue;

            col.Item().PaddingTop(6).ShowEntire().Column(bloco =>
            {
                bloco.Item().Background(cor).PaddingVertical(5).PaddingHorizontal(9).Row(r =>
                {
                    r.RelativeItem().Text(titulo.ToUpper(Pt)).FontSize(8.5f).Bold().FontColor(Colors.White).LetterSpacing(0.05f);
                    r.AutoItem().Text(Plural(lista.Count, "computador", "computadores")).FontSize(8).Bold().FontColor(Colors.White);
                });
                TabelaComputadores(bloco, lista.Take(3).ToList(), 0);
            });
            if (lista.Count > 3) TabelaComputadores(col, lista.Skip(3).ToList(), 3);
            col.Item().Height(10);
        }
        Legenda(col, "Tabela 4 — Computadores com HDD e ação recomendada. Idade calculada desde a data de aquisição («—» quando não registada).");
    }

    private static void TabelaComputadores(ColumnDescriptor col, IReadOnlyList<ComputadorHdd> lista, int inicio)
    {
        col.Item().Table(t =>
        {
            t.ColumnsDefinition(c =>
            {
                c.RelativeColumn(2.2f);
                c.RelativeColumn(2.5f);
                c.RelativeColumn(1.5f);
                c.RelativeColumn(1.35f);
                c.RelativeColumn(0.95f);
                c.RelativeColumn(0.9f);
                c.RelativeColumn(1.9f);
            });
            if (inicio == 0)
                t.Header(h =>
                {
                    foreach (var cab in new[] { "Escola", "Equipamento", "Processador", "Memória", "Disco", "Idade", "Observação" })
                        h.Cell().Element(c => c.Background(Fundo).BorderBottom(1).BorderColor(Contorno).PaddingVertical(4).PaddingHorizontal(5))
                            .Text(cab).FontSize(7).Bold().FontColor(Navy);
                });
            for (var i = 0; i < lista.Count; i++)
            {
                var e = lista[i];
                var n = inicio + i;
                IContainer Cel(IContainer c) => c.Background(n % 2 == 0 ? "#FFFFFF" : Fundo).BorderBottom(0.5f).BorderColor(Contorno)
                    .PaddingVertical(3.5f).PaddingHorizontal(5);
                t.Cell().Element(Cel).Column(c =>
                {
                    c.Item().Text(e.Escola).FontSize(7.5f).Bold().FontColor(Navy).LineHeight(1.15f);
                    c.Item().Text(e.Agrupamento).FontSize(6.5f).FontColor(TextoSuave);
                });
                t.Cell().Element(Cel).Column(c =>
                {
                    c.Item().Text(string.IsNullOrWhiteSpace(e.MarcaModelo) ? e.Tipo : e.MarcaModelo).FontSize(7.5f).FontColor(Texto).LineHeight(1.15f);
                    var ident = string.Join(" · ", new[]
                    {
                        e.Tipo,
                        string.IsNullOrWhiteSpace(e.Inventario) ? null : $"Inv. {e.Inventario}",
                        string.IsNullOrWhiteSpace(e.NumeroSerie) ? null : $"S/N {e.NumeroSerie}"
                    }.Where(s => s != null));
                    c.Item().Text(ident).FontSize(6.3f).FontColor(TextoSuave).LineHeight(1.15f);
                });
                t.Cell().Element(Cel).Text(string.IsNullOrWhiteSpace(e.Processador) ? "—" : e.Processador).FontSize(7).LineHeight(1.15f);
                t.Cell().Element(Cel).Text(e.Memoria).FontSize(7.2f);
                t.Cell().Element(Cel).Text(e.Disco).FontSize(7.2f);
                t.Cell().Element(Cel).Text(e.Idade == null ? "—" : $"{N(Math.Floor(e.Idade.Value))} anos").FontSize(7.2f);
                t.Cell().Element(Cel).Text(e.Motivo).FontSize(7).FontColor(Texto).LineHeight(1.15f);
            }
        });
    }

    // =========================================================================================
    // 08 — Conclusões e notas
    // =========================================================================================

    private static void ComporConclusoes(ColumnDescriptor col, RelatorioDiscosDados d)
    {
        AberturaCapitulo(col, SecConclusoes, Numero(SecConclusoes), "Conclusões e Notas Metodológicas",
            "Balanço do diagnóstico e explicação da forma como os dados foram tratados.");

        var conclusoes = new List<string>
        {
            d.Hdd == 0
                ? "Todos os computadores registados já têm disco rápido."
                : $"{Pct(d.Rapidos, d.ComInformacao)} dos computadores registados já têm disco rápido; os {N(d.Hdd)} com HDD são o " +
                  "principal ponto de lentidão identificado no parque."
        };
        if (d.Hdd > 0)
        {
            var aposUpgrade = d.Rapidos + d.AcoesUpgradeSsd + d.AcoesUpgradeSsdMemoria;
            conclusoes.Add($"Com os upgrades propostos ({N(d.AcoesUpgradeSsd + d.AcoesUpgradeSsdMemoria)} computadores), a proporção " +
                           $"de computadores com disco rápido passa para {Pct(aposUpgrade, d.ComInformacao)}, sem compra de equipamento novo.");
            if (d.AcoesSubstituicao > 0)
                conclusoes.Add($"{Plural(d.AcoesSubstituicao, "computador deve", "computadores devem")} ser considerados no próximo " +
                               "plano de renovação, em vez de receberem componentes novos.");
        }
        if (d.Nvme > 0)
            conclusoes.Add("As aquisições recentes já vêm com SSD NVMe: o problema dos discos lentos não se renova e tende a " +
                           "desaparecer com a substituição natural do equipamento antigo.");
        if (d.RapidosComPoucaMemoria > 0)
            conclusoes.Add($"O próximo passo, depois dos discos, é a memória: {N(d.RapidosComPoucaMemoria)} computadores com disco rápido " +
                           "têm 4 GB ou menos.");
        Lista(col, conclusoes, Turquesa, "Conclusões");

        Lista(col, new[]
        {
            "Fonte: inventário de equipamento da aplicação DSM (DISIA School Manager), à data de emissão do relatório.",
            "Computadores analisados: equipamentos dos tipos computador de secretária, mini PC, portátil e servidor, em qualquer " +
            "estado exceto «Abatido».",
            "Tecnologia de disco: campo «Tipo de Disco» do inventário. «SSD» corresponde a SSD SATA e «NVMe» a SSD M.2 PCIe.",
            "Idade: calculada desde a data de aquisição registada; computadores sem data entram nas restantes análises, mas não " +
            "nas de idade nem no gráfico de dispersão.",
            "Associação: coeficiente V de Cramér entre a presença de HDD e cada característica (tabela de contingência 2 × k), " +
            "excluindo as categorias sem informação. Mede a intensidade da relação, não uma relação de causa e efeito.",
            "Velocidades e tempos de acesso: valores indicativos de referência para cada tecnologia, não medições feitas nos " +
            "equipamentos do parque.",
            "A ação recomendada resulta de regras automáticas (capítulo " + Numero(SecPlano).ToString("00") + ") e deve ser confirmada " +
            "no local, sobretudo nos computadores com campos do inventário por preencher."
        }, TextoSuave, "Notas metodológicas");

        if (d.InventarioEmCurso)
            Destaque(col, "Inventário em curso",
                "Os resultados refletem apenas os computadores já registados no inventário, que está a ser completado à medida " +
                "que se realizam as intervenções nas escolas. O relatório pode ser emitido novamente a qualquer momento para " +
                "obter a situação atualizada.",
                "#B45309", "#FFFBEB", "!");
    }
}
