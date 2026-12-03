using LeiriaDISIA.Services.RelatorioAnual;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using static LeiriaDISIA.Services.RelatorioAnual.RelatorioAnualPdf;

namespace LeiriaDISIA.Services.RelatorioMensal;

public static partial class RelatorioMensalPdf
{
    // =========================================================================================
    // 07 — Acumulado do ano / Retrospetiva (dezembro)
    // =========================================================================================

    private static void ComporAno(ColumnDescriptor col, DadosRelatorioMensal d)
    {
        AberturaCapitulo(col, SecAno, Numero(d, SecAno), TituloAno(d),
            d.FechoDoAno
                ? $"Com o fecho de dezembro, este capítulo reúne o ano de {d.Ano} em revista: o volume de trabalho mês a mês, o " +
                  "território coberto, as áreas de intervenção, os agrupamentos apoiados e os marcos que definiram o ano."
                : $"O caminho percorrido de janeiro a {NomeMesMin(d.Mes)} de {d.Ano}: volume de trabalho, evolução mensal e " +
                  "território coberto desde o início do ano.");

        var pctEscolasAno = d.TotalEdificios > 0 ? $"{Pct(d.EscolasApoiadasAno, d.TotalEdificios)} dos edifícios escolares" : "";
        Kpis(col,
            (N(d.IntervencoesAno), "Intervenções nas escolas", $"média de {N(d.MediaMensalIntervencoes, 1)} por mês", Azul),
            (N(d.EscolasApoiadasAno), "Escolas e JI apoiados", pctEscolasAno, TurquesaEscuro),
            (N(d.PedidosConcluidosAno), "Pedidos concluídos", $"{N(d.PedidosAno)} recebidos", Laranja),
            (N(d.DisiaAno), "Atividades da DISIA", "fora das escolas", Roxo));
        Kpis(col,
            (N(d.DiasNoTerrenoAno), "Dias com intervenções", "nas escolas", AzulMedio),
            (d.KmEstimadosAno > 0 ? N(d.KmEstimadosAno) : "—", "Quilómetros estimados", "deslocações às escolas", Turquesa),
            (N(d.SigaAno), "Operações na plataforma SIGA", $"{Plural(d.SigaPorMes.Count(m => m.Total > 0), "mês", "meses")} com registo", "#0369A1"),
            (N(d.NovosEntreguesAno), "Equipamentos novos instalados", "nas escolas", Verde));

        var meses = Enumerable.Range(0, 12).Select(m => MesesCurto[m]).ToList();
        col.Item().ShowEntire().Column(bloco =>
        {
            Subtitulo(bloco, "Intervenções mês a mês");
            bloco.Item().Height(150).Svg(size => GraficosSvg.Colunas(size.Width, size.Height, meses, d.IntervencoesPorMesAno,
                AzulMedio, Turquesa, mostrarMedia: true, limiteMedia: d.Mes, rotuloMedia: "Média mensal", indiceDestaque: d.Mes - 1,
                rotuloMediaAEsquerda: true));
            Legenda(bloco, $"Figura 12 — Intervenções em cada mês de {d.Ano}; a coluna turquesa é {NomeMesMin(d.Mes)}.");
        });

        col.Item().ShowEntire().Column(bloco =>
        {
            Subtitulo(bloco, "Trabalho acumulado");
            bloco.Item().Height(130).Svg(size => GraficosSvg.LinhaAcumulada(size.Width, size.Height, meses, d.IntervencoesPorMesAno,
                d.Mes - 1, Azul, "intervenções"));
            Legenda(bloco, "Figura 13 — Intervenções acumuladas desde janeiro.");
        });
        Paragrafo(col, TextoEvolucao(d));

        // ---- Mapa do ano ----
        var freguesias = FreguesiasComValores(d, p => p.IntervencoesAno);
        if (freguesias.Any(f => f.Valor > 0))
        {
            col.Item().ShowEntire().Column(bloco =>
            {
                Subtitulo(bloco, d.FechoDoAno ? $"O território apoiado em {d.Ano}" : "O território apoiado desde janeiro");
                bloco.Item().Height(330).Layers(l =>
                {
                    l.Layer().Svg(size => GraficosSvg.Cartao(size.Width, size.Height, "#FFFFFF", Contorno));
                    l.PrimaryLayer().Padding(6).Svg(size => GraficosSvg.MapaConcelho(size.Width, size.Height, freguesias,
                        PontosMapa(d, p => p.IntervencoesAno), TurquesaEscuro, Azul, true, "intervenções por freguesia"));
                });
                Legenda(bloco, $"Figura 14 — Intervenções acumuladas no ano por freguesia; cada círculo é uma escola apoiada.");
            });
            var semApoio = d.Pontos.Count(p => p.IntervencoesAno == 0);
            Paragrafo(col, TextoMapa(d, freguesias, p => p.IntervencoesAno, "no ano") +
                           (semApoio > 0 ? $" {Plural(semApoio, "escola com localização registada ainda não precisou", "escolas com localização registada ainda não precisaram")} de intervenção este ano." : ""));
        }

        // ---- Agrupamento × mês ----
        if (d.AgrupamentosAno.Count > 0)
            col.Item().ShowEntire().Column(bloco =>
            {
                Subtitulo(bloco, "Agrupamentos ao longo do ano");
                var colunas = Enumerable.Range(0, d.Mes).Select(m => MesesCurto[m]).ToList();
                bloco.Item().Height(GraficosSvg.AlturaMapaCalor(d.AgrupamentosAno.Count, 18)).Svg(size =>
                    GraficosSvg.MapaCalor(size.Width, d.AgrupamentosAno.Select(a => a.Abreviatura).ToList(), colunas,
                        d.AgrupamentosAno.Select(a => (IReadOnlyList<int>)a.PorMes.Take(d.Mes).ToList()).ToList(), Azul, 46, 18));
                Legenda(bloco, "Figura 15 — Intervenções por agrupamento e por mês (cor mais intensa = mais intervenções).");
            });

        // ---- Áreas do ano ----
        if (d.CategoriasAno.Count > 0)
            col.Item().ShowEntire().Column(bloco =>
            {
                Subtitulo(bloco, "Áreas de intervenção no ano");
                bloco.Item().Height(GraficosSvg.AlturaBarrasHorizontais(d.CategoriasAno.Count, 21)).Svg(size =>
                    GraficosSvg.BarrasHorizontais(size.Width, d.CategoriasAno.Select(c => (c.Nome, c.Valor)).ToList(), Azul,
                        d.CategoriasAno.Select(c => c.CorHex).ToList(), larguraRotulo: 150, alturaLinha: 21));
                Legenda(bloco, "Figura 16 — Áreas de intervenção acumuladas no ano.");
            });

        // ---- Tabela mês a mês ----
        TabelaMesAMes(col, d);

        // ---- Escolas mais apoiadas ----
        if (d.TopEscolasAno.Count > 0)
            col.Item().ShowEntire().Column(bloco =>
            {
                Subtitulo(bloco, "Escolas mais apoiadas no ano");
                bloco.Item().Table(t =>
                {
                    t.ColumnsDefinition(c =>
                    {
                        c.ConstantColumn(24);
                        c.RelativeColumn(3.6f);
                        c.RelativeColumn(0.9f);
                        c.RelativeColumn(0.9f);
                        c.RelativeColumn(2.6f);
                    });
                    t.Header(h =>
                    {
                        foreach (var cab in new[] { "#", "Escola", "Agrup.", "Interv.", "Áreas principais" })
                            h.Cell().Element(CelulaCabecalho).Text(cab).FontSize(7.2f).Bold().FontColor(Colors.White);
                    });
                    for (var i = 0; i < d.TopEscolasAno.Count; i++)
                    {
                        var e = d.TopEscolasAno[i];
                        var n = i;
                        t.Cell().Element(c => CelulaDados(c, n)).Text((i + 1).ToString()).FontSize(9).Bold().FontColor(Turquesa);
                        t.Cell().Element(c => CelulaDados(c, n)).Text(e.Nome).FontSize(8).FontColor(Navy);
                        t.Cell().Element(c => CelulaDados(c, n)).Text(e.Agrupamento).FontSize(7.5f).Bold().FontColor(Azul);
                        t.Cell().Element(c => CelulaDados(c, n)).Text(N(e.Intervencoes)).FontSize(8).Bold();
                        t.Cell().Element(c => CelulaDados(c, n)).Text(e.Areas).FontSize(7.3f);
                    }
                });
                Legenda(bloco, "Tabela 7 — As cinco escolas com mais intervenções no ano.");
            });

        if (d.FechoDoAno)
        {
            Lista(col, MarcosDoAno(d), Turquesa, $"Marcos de {d.Ano}");
            Destaque(col, "Um ano de trabalho",
                $"Em {d.Ano} foram realizadas {N(d.IntervencoesAno)} intervenções em {N(d.EscolasApoiadasAno)} escolas e jardins de " +
                $"infância, concluídos {N(d.PedidosConcluidosAno)} pedidos de intervenção, realizadas {N(d.DisiaAno)} atividades da " +
                $"DISIA e {N(d.SigaAno)} operações na plataforma SIGA" +
                (d.KmEstimadosAno > 0 ? $", com cerca de {N(d.KmEstimadosAno)} km percorridos ao serviço das escolas do concelho" : "") +
                ". Um trabalho contínuo, registado e mensurável, que garante o funcionamento dos recursos tecnológicos " +
                "de que as escolas dependem todos os dias.",
                TurquesaEscuro, "#ECFEFF", "●");
        }
    }

    private static string TextoEvolucao(DadosRelatorioMensal d)
    {
        var valores = d.IntervencoesPorMesAno.Take(d.Mes).ToArray();
        if (valores.Sum() == 0) return "Ainda não há intervenções registadas este ano.";
        var max = valores.Max();
        var mesMax = Array.IndexOf(valores, max) + 1;
        var texto = $"Desde janeiro somam-se {N(valores.Sum())} intervenções, uma média de {N(d.MediaMensalIntervencoes, 1)} por mês. " +
                    $"O mês com mais intervenções foi {NomeMesMin(mesMax)} ({N(max)})";
        texto += mesMax == d.Mes ? $" — o próprio mês deste relatório." : ".";
        var ferias = valores.Length >= 8 ? valores[7] : -1;
        if (ferias >= 0 && ferias < d.MediaMensalIntervencoes * 0.4 && d.Mes >= 9)
            texto += " A quebra de agosto acompanha a interrupção letiva, e a retoma de setembro reflete a preparação do novo ano escolar.";
        return texto;
    }

    private static void TabelaMesAMes(ColumnDescriptor col, DadosRelatorioMensal d)
    {
        var sigaPorMes = new int[12];
        foreach (var s in d.SigaPorMes) sigaPorMes[s.Mes - 1] = s.Total;
        var maxInterv = d.IntervencoesPorMesAno.Take(d.Mes).DefaultIfEmpty(0).Max();

        col.Item().ShowEntire().Column(bloco =>
        {
            Subtitulo(bloco, d.FechoDoAno ? $"{d.Ano} mês a mês" : "O ano até agora, mês a mês");
            bloco.Item().Table(t =>
            {
                t.ColumnsDefinition(c =>
                {
                    c.RelativeColumn(1.4f);
                    for (var i = 0; i < 6; i++) c.RelativeColumn(1);
                });
                t.Header(h =>
                {
                    foreach (var cab in new[] { "Mês", "Intervenções", "Escolas", "Pedidos receb.", "Pedidos concl.", "DISIA", "SIGA" })
                        h.Cell().Element(CelulaCabecalho).AlignCenter().Text(cab).FontSize(7.2f).Bold().FontColor(Colors.White);
                });
                for (var m = 0; m < d.Mes; m++)
                {
                    var n = m;
                    var destaque = m == d.Mes - 1;
                    IContainer Cel(IContainer c) => destaque
                        ? c.Background("#E0F7FA").BorderBottom(0.5f).BorderColor(Contorno).PaddingVertical(3.5f).PaddingHorizontal(5)
                        : CelulaDados(c, n);
                    t.Cell().Element(Cel).Text(NomeMes(m + 1)).FontSize(8).Bold().FontColor(Navy);
                    var vi = d.IntervencoesPorMesAno[m];
                    t.Cell().Element(Cel).AlignCenter().Text(N(vi)).FontSize(8).Bold().FontColor(vi == maxInterv && vi > 0 ? TurquesaEscuro : Navy);
                    t.Cell().Element(Cel).AlignCenter().Text(N(d.EscolasPorMesAno[m])).FontSize(8);
                    t.Cell().Element(Cel).AlignCenter().Text(N(d.PedidosRecebidosPorMes[m])).FontSize(8);
                    t.Cell().Element(Cel).AlignCenter().Text(N(d.PedidosConcluidosPorMes[m])).FontSize(8);
                    t.Cell().Element(Cel).AlignCenter().Text(N(d.DisiaPorMesAno[m])).FontSize(8);
                    t.Cell().Element(Cel).AlignCenter().Text(sigaPorMes[m] > 0 ? N(sigaPorMes[m]) : "—").FontSize(8);
                }
                IContainer Tot(IContainer c) => c.Background(Navy).PaddingVertical(4).PaddingHorizontal(5);
                t.Cell().Element(Tot).Text("Total").FontSize(8).Bold().FontColor(Colors.White);
                foreach (var v in new[] { d.IntervencoesAno, d.EscolasApoiadasAno, d.PedidosAno, d.PedidosConcluidosAno, d.DisiaAno, d.SigaAno })
                    t.Cell().Element(Tot).AlignCenter().Text(N(v)).FontSize(8).Bold().FontColor(Colors.White);
            });
            Legenda(bloco, "Tabela 6 — Indicadores de cada mês. «Escolas» no total conta cada escola uma só vez no ano; " +
                           $"{NomeMesMin(d.Mes)} em destaque.");
        });
    }

    private static List<string> MarcosDoAno(DadosRelatorioMensal d)
    {
        var lista = new List<string>();
        var valores = d.IntervencoesPorMesAno.Take(d.Mes).ToArray();
        if (valores.Sum() > 0)
        {
            var max = valores.Max();
            lista.Add($"Mês mais intenso: {NomeMesMin(Array.IndexOf(valores, max) + 1)}, com {N(max)} intervenções.");
        }
        if (d.DiaComMaisIntervencoes is { } dia)
            lista.Add($"Dia com mais intervenções: {dia.ToString("d 'de' MMMM", Pt)}, com {N(d.MaximoIntervencoesNumDia)} intervenções numa só jornada.");
        if (d.TopEscolasAno.FirstOrDefault() is { } escola)
            lista.Add($"Escola mais apoiada: {escola.Nome} ({escola.Agrupamento}), com {N(escola.Intervencoes)} intervenções.");
        if (d.CategoriasAno.FirstOrDefault() is { } cat)
            lista.Add($"Área dominante: {cat.Nome}, com {Pct(cat.Valor, d.CategoriasAno.Sum(c => c.Valor))} das áreas intervencionadas.");
        if (d.AgrupamentosAno.FirstOrDefault() is { } agr)
            lista.Add($"Agrupamento mais apoiado: {agr.Nome} ({N(agr.Total)} intervenções).");
        if (d.TotalEdificios > 0)
            lista.Add($"Cobertura: {N(d.EscolasApoiadasAno)} dos {N(d.TotalEdificios)} edifícios escolares receberam pelo menos uma intervenção " +
                      $"({Pct(d.EscolasApoiadasAno, d.TotalEdificios)}).");
        if (d.PedidosConcluidosAno > 0 && d.TempoMedioAno != null)
            lista.Add($"Pedidos: {N(d.PedidosConcluidosAno)} concluídos, em média em {Dias(d.TempoMedioAno.Value)} (sem contar o tempo em espera).");
        return lista;
    }

    // =========================================================================================
    // 08 — Reflexão crítica
    // =========================================================================================

    private static void ComporReflexao(ColumnDescriptor col, DadosRelatorioMensal d)
    {
        AberturaCapitulo(col, SecReflexao, Numero(d, SecReflexao), "Reflexão Crítica",
            $"Leitura pessoal do mês de {MesAno(d)}: o balanço do trabalho realizado, os desafios encontrados, as propostas " +
            "de melhoria e uma nota final.");

        void Bloco(int numero, string titulo, string? texto, string cor)
        {
            var paragrafos = string.IsNullOrWhiteSpace(texto)
                ? new List<string>()
                : texto.Replace("\r\n", "\n").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
            col.Item().PaddingBottom(4).ShowEntire().Column(c =>
            {
                c.Item().PaddingTop(6).PaddingBottom(6).Row(r =>
                {
                    r.ConstantItem(26).Height(26).Layers(l =>
                    {
                        l.PrimaryLayer().Svg(size => $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"26\" height=\"26\"><circle cx=\"13\" cy=\"13\" r=\"12\" fill=\"{cor}\" /></svg>");
                        l.Layer().AlignCenter().AlignMiddle().Text(numero.ToString()).FontSize(11).Bold().FontColor(Colors.White);
                    });
                    r.RelativeItem().PaddingLeft(9).AlignMiddle().Text(titulo).FontSize(13).Bold().FontColor(Navy);
                });
                if (paragrafos.Count == 0)
                    c.Item().PaddingLeft(35).Text("(Texto não preenchido para este mês.)").FontSize(9.5f).Italic().FontColor(TextoSuave);
                else
                    ParagrafoReflexao(c, paragrafos[0], cor);
            });
            foreach (var p in paragrafos.Skip(1))
                ParagrafoReflexao(col, p, cor);
            col.Item().PaddingLeft(35).PaddingTop(2).PaddingBottom(8).Height(0.6f).Background(Contorno);
        }

        Bloco(1, "Balanço geral do mês", d.TextoBalanco, Azul);
        Bloco(2, "Principais desafios e constrangimentos", d.TextoDesafios, Laranja);
        Bloco(3, "Propostas de melhoria para os próximos meses", d.TextoPropostas, Verde);
        Bloco(4, "Nota final", d.TextoNotaFinal, Turquesa);

        // Assinatura
        col.Item().PaddingTop(18).ShowEntire().Row(r =>
        {
            r.RelativeItem();
            r.ConstantItem(230).Column(c =>
            {
                c.Item().AlignCenter().Text($"Leiria, {d.DataGeracao.ToString("d 'de' MMMM 'de' yyyy", Pt)}").FontSize(9).FontColor(TextoSuave);
                c.Item().PaddingTop(30).Height(0.8f).Background(Texto);
                if (!string.IsNullOrWhiteSpace(d.Autor))
                    c.Item().PaddingTop(4).AlignCenter().Text(d.Autor).FontSize(9.5f).Bold().FontColor(Navy);
                if (!string.IsNullOrWhiteSpace(d.Divisao))
                    c.Item().AlignCenter().Text(d.Divisao).FontSize(8).FontColor(TextoSuave);
            });
        });
    }

    /// <summary>Parágrafo da reflexão: linhas curtas numeradas ("1. Criação de …") passam a
    /// subtítulos; linhas começadas por "-", "•" ou "*" passam a pontos de lista.</summary>
    private static void ParagrafoReflexao(ColumnDescriptor col, string texto, string cor)
    {
        var numerado = System.Text.RegularExpressions.Regex.Match(texto, @"^(\d{1,2})[\.\)]\s+(.+)$");
        if (numerado.Success && texto.Length <= 110 && !texto.TrimEnd().EndsWith('.'))
        {
            col.Item().PaddingLeft(35).PaddingTop(4).PaddingBottom(4).Row(r =>
            {
                r.AutoItem().Text($"{numerado.Groups[1].Value}.").FontSize(9.8f).Bold().FontColor(cor);
                r.RelativeItem().PaddingLeft(5).Text(numerado.Groups[2].Value).FontSize(9.8f).Bold().FontColor(Navy);
            });
            return;
        }
        var marcador = System.Text.RegularExpressions.Regex.Match(texto, @"^[-•*·]\s+(.+)$");
        if (marcador.Success)
        {
            col.Item().PaddingLeft(35).PaddingBottom(5).Row(r =>
            {
                r.ConstantItem(12).PaddingTop(4).Width(5).Height(5).Background(cor);
                r.RelativeItem().Text(marcador.Groups[1].Value).FontSize(9.8f).FontColor(Texto).LineHeight(1.45f).Justify();
            });
            return;
        }
        col.Item().PaddingLeft(35).PaddingBottom(6).Text(texto).FontSize(9.8f).FontColor(Texto).LineHeight(1.45f).Justify();
    }

    // =========================================================================================
    // Anexo — Dashboard
    // =========================================================================================

    private static void ComporAnexoDashboard(ColumnDescriptor col, DadosRelatorioMensal d)
    {
        AberturaCapitulo(col, SecAnexo, Numero(d, SecAnexo), "Anexo — Dashboard da Aplicação",
            $"Vista geral do Dashboard da aplicação DSM tal como estava a {d.DataReferencia.ToString("d 'de' MMMM 'de' yyyy", Pt)} " +
            "(equipamento e intervenções).");

        void Imagem(IContainer c, byte[] img) => c.Border(0.8f).BorderColor(Contorno).Padding(5).Image(img).FitWidth();

        if (d.DashKpis is { Length: > 0 } kpis) col.Item().PaddingBottom(10).Element(c => Imagem(c, kpis));

        void Par(byte[]? a, byte[]? b)
        {
            if (a is not { Length: > 0 } && b is not { Length: > 0 }) return;
            col.Item().PaddingBottom(10).ShowEntire().Row(r =>
            {
                if (a is { Length: > 0 }) r.RelativeItem().Element(c => Imagem(c, a));
                if (a is { Length: > 0 } && b is { Length: > 0 }) r.ConstantItem(10);
                if (b is { Length: > 0 }) r.RelativeItem().Element(c => Imagem(c, b));
            });
        }
        Par(d.DashGauges, d.DashPorMes);
        Par(d.DashCategoriaAno, d.DashCategoriaMes);
        Legenda(col, "Figura 17 — Dashboard da aplicação: parque de equipamento, intervenções por mês e por categoria.");
    }
}
