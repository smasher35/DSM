using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace LeiriaDISIA.Services.RelatorioAnual;

public static partial class RelatorioAnualPdf
{
    // ---- Auxiliares de análise ----

    /// <summary>Meses que contam para médias (no ano em curso, só até ao mês atual).</summary>
    private static int MesesConsiderados(RelatorioAnualDados d) => Math.Clamp(d.UltimoMesComDados, 1, 12);

    private static (int Mes, int Valor) Maximo(int[] porMes)
    {
        var max = porMes.Max();
        return (Array.IndexOf(porMes, max), max);
    }

    private static string ListaNatural(IReadOnlyList<string> itens) => itens.Count switch
    {
        0 => "",
        1 => itens[0],
        _ => string.Join(", ", itens.Take(itens.Count - 1)) + " e " + itens[^1]
    };

    // =========================================================================================
    // 01 — Sumário Executivo
    // =========================================================================================

    private static void ComporSumarioExecutivo(ColumnDescriptor col, RelatorioAnualDados d)
    {
        var di = d.Intervencoes;
        var cobertura = d.Escolas.TotalAtivas > 0 ? 100.0 * d.Escolas.Intervencionadas / d.Escolas.TotalAtivas : 0;
        var p = d.Pedidos;

        AberturaCapitulo(col, SecSumario, NumeroCapitulo(d, SecSumario), "Sumário Executivo",
            $"Uma visão de conjunto do ano de {d.Ano}: os grandes números, a forma como o trabalho se distribuiu e os " +
            "resultados que mais se destacam. Os capítulos seguintes detalham cada uma destas áreas.");

        var resumo = $"Em {d.Ano}, a DISIA realizou {N(di.Total)} intervenções técnicas em {N(d.Escolas.Intervencionadas)} " +
                     $"escolas e jardins de infância do concelho, o que corresponde a {N(cobertura)}% da rede escolar ativa " +
                     $"({N(d.Escolas.TotalAtivas)} estabelecimentos). ";
        if (p.Recebidos > 0)
            resumo += $"Foram recebidos {N(p.Recebidos)} pedidos de intervenção, dos quais {N(p.Concluidos)} se encontram concluídos " +
                      $"({Pct(p.Concluidos, p.Recebidos)})" +
                      (p.TempoMedianoDias != null ? $", com um tempo mediano de conclusão de {Dias(p.TempoMedianoDias.Value)}" : "") + ". ";
        var complementos = new List<string>();
        if (!d.ApenasEscolas && d.AtividadesDisia.Total > 0) complementos.Add($"{N(d.AtividadesDisia.Total)} atividades da DISIA");
        if (d.Siga.TotalOperacoes > 0) complementos.Add($"{N(d.Siga.TotalOperacoes)} operações de gestão na plataforma SIGA");
        if (d.Equipamento.NovosEntregues > 0) complementos.Add($"a entrega de {N(d.Equipamento.NovosEntregues)} equipamentos novos");
        if (d.Equipamento.Recolhas > 0) complementos.Add($"{N(d.Equipamento.Recolhas)} equipamentos recolhidos para reparação");
        if (complementos.Count > 0)
            resumo += $"Em paralelo, foram registadas {ListaNatural(complementos)}.";
        Paragrafo(col, resumo);

        Kpis(col,
            (N(di.Total), "Intervenções nas escolas", $"{N(di.TotalAreasIntervencionadas)} áreas técnicas envolvidas", Azul),
            (N(d.Escolas.Intervencionadas), "Escolas e JI apoiados", $"{N(cobertura)}% da rede ativa", TurquesaEscuro),
            (N(p.Recebidos), "Pedidos de intervenção", p.Recebidos > 0 ? $"{Pct(p.Concluidos, p.Recebidos)} concluídos" : "sem registos", Laranja),
            (p.TempoMedianoDias != null ? N(p.TempoMedianoDias.Value, 1) : "—", "Dias (mediana) por pedido",
                p.PercentagemAte7Dias != null ? $"{N(p.PercentagemAte7Dias.Value)}% resolvidos até 7 dias" : "", Verde));
        Kpis(col,
            d.ApenasEscolas
                ? (N(d.Logistica.DiasComIntervencoes), "Dias de trabalho nas escolas", $"{N(d.Logistica.Deslocacoes)} deslocações", Roxo)
                : (N(d.AtividadesDisia.Total), "Atividades DISIA", $"{N(d.AtividadesDisia.PorCategoria.Count)} áreas de atividade", Roxo),
            (N(d.Equipamento.NovosEntregues), "Equipamentos novos entregues",
                d.Equipamento.EscolasComEquipamentoNovo > 1 ? $"em {N(d.Equipamento.EscolasComEquipamentoNovo)} escolas" : "instalados e registados", AzulMedio),
            (N(d.Equipamento.Recolhas), "Recolhas para reparação",
                d.Equipamento.TempoMedioReparacaoDias != null ? $"{N(d.Equipamento.TempoMedioReparacaoDias.Value, 1)} dias em média" : "", Vermelho),
            (N(d.Logistica.KmEstimados), "Km percorridos (estimativa)", $"{N(d.Logistica.Deslocacoes)} deslocações", Navy));

        col.Item().ShowEntire().Column(c =>
        {
            Subtitulo(c, "O ano em revista");
            Grafico(c, 135, (w, h) => GraficosSvg.Colunas(w, h, MesesCurto, di.PorMes, Azul, Turquesa,
                limiteMedia: MesesConsiderados(d), rotuloMedia: "Média mensal",
                serieComparacao: di.PorMesAnoAnterior, rotuloComparacao: di.PorMesAnoAnterior != null ? $"--- {d.Ano - 1}" : null));
            Legenda(c, $"Figura 1 — Intervenções nas escolas por mês, {d.Ano}.");
        });

        Lista(col, DestaquesDoAno(d), titulo: "Destaques do ano");
    }

    private static List<string> DestaquesDoAno(RelatorioAnualDados d)
    {
        var lista = new List<string>();
        var di = d.Intervencoes;

        if (di.Total > 0)
        {
            var (mes, valor) = Maximo(di.PorMes);
            var media = di.PorMes.Take(MesesConsiderados(d)).Average();
            var texto = $"{char.ToUpper(MesesNome[mes][0])}{MesesNome[mes][1..]} foi o mês de maior atividade, com {N(valor)} intervenções";
            if (media > 0) texto += $" — {N(valor / media, 1)} vezes a média mensal ({N(media, 1)})";
            if (mes == 8) texto += ", reflexo da preparação e arranque do ano letivo";
            lista.Add(texto + ".");
        }

        var topAgr = d.Agrupamentos.FirstOrDefault(a => a.Intervencoes > 0);
        if (topAgr != null && di.Total > 0)
            lista.Add($"O Agrupamento {Titulo(topAgr.Nome)} concentrou a maior parte do apoio, com {N(topAgr.Intervencoes)} intervenções " +
                      $"({Pct(topAgr.Intervencoes, di.Total)} do total).");

        var topCat = d.Categorias.FirstOrDefault();
        if (topCat != null && di.Total > 0)
            lista.Add($"{topCat.Nome} foi a área técnica mais intervencionada, presente em {N(topCat.Total)} intervenções " +
                      $"({Pct(topCat.Total, di.Total)}).");

        if (di.Total > 0)
            lista.Add(di.Fechadas == di.Total
                ? "Todas as intervenções registadas no ano ficaram fechadas, sem situações pendentes."
                : $"{Pct(di.Fechadas, di.Total)} das intervenções ficaram fechadas; {N(di.Total - di.Fechadas)} aguardam ainda conclusão.");

        if (d.Pedidos.PercentagemAte7Dias != null)
            lista.Add($"{N(d.Pedidos.PercentagemAte7Dias.Value)}% dos pedidos de intervenção concluídos foram resolvidos em 7 dias ou menos.");

        if (d.Equipamento.TotalParque > 0)
            lista.Add($"O inventário do parque informático escolar soma {N(d.Equipamento.TotalParque)} equipamentos em uso, " +
                      $"dos quais {N(d.Equipamento.Computadores)} computadores" +
                      (d.InventarioEmCurso ? " — inventário ainda em curso, a completar à medida que se realizam as intervenções nas escolas." : "."));

        if (d.Equipamento.ComputadoresWindows10 > 0)
            lista.Add($"Ponto de atenção: {N(d.Equipamento.ComputadoresWindows10)} computadores ainda utilizam o Windows 10, " +
                      "cujo suporte gratuito terminou em outubro de 2025.");
        return lista;
    }

    /// <summary>Nome de agrupamento registado em maiúsculas → "Rainha Santa Isabel".</summary>
    internal static string Titulo(string nome)
    {
        if (string.IsNullOrWhiteSpace(nome) || nome.Any(char.IsLower)) return nome;
        var minusculas = new HashSet<string> { "de", "do", "da", "dos", "das", "e" };
        var palavras = nome.ToLower(Pt).Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select((p, i) => i > 0 && minusculas.Contains(p) ? p
                : p.Length <= 2 && p.EndsWith('.') ? p.ToUpper(Pt)
                : char.ToUpper(p[0]) + p[1..]);
        return string.Join(" ", palavras);
    }

    // =========================================================================================
    // 02 — Intervenções nas Escolas
    // =========================================================================================

    private static void ComporIntervencoes(ColumnDescriptor col, RelatorioAnualDados d)
    {
        var di = d.Intervencoes;
        AberturaCapitulo(col, SecIntervencoes, NumeroCapitulo(d, SecIntervencoes), "Intervenções nas Escolas",
            "As intervenções são o núcleo do trabalho de apoio às escolas: cada deslocação para resolver um problema, " +
            "instalar ou configurar equipamento, ou dar suporte aos utilizadores. Este capítulo analisa como se " +
            "distribuíram ao longo do ano e pela semana, que parte da rede escolar abrangeram e como foram concluídas.");

        if (di.Total == 0)
        {
            SemRegistos(col, $"Não há intervenções registadas em {d.Ano}.");
            return;
        }

        var meses = MesesConsiderados(d);
        var media = di.PorMes.Take(meses).Average();
        var (mesMax, valorMax) = Maximo(di.PorMes);
        var mesesAtivos = di.PorMes.Take(meses).Select((v, i) => (v, i)).Where(x => x.v > 0).ToList();
        var (vMin, iMin) = mesesAtivos.Count > 0 ? mesesAtivos.MinBy(x => x.v) : (0, 0);

        Kpis(col,
            (N(di.Total), "Intervenções no ano", $"{N(di.TotalAreasIntervencionadas)} áreas técnicas", Azul),
            (N(media, 1), "Média mensal", meses < 12 ? $"janeiro a {MesesNome[meses - 1]}" : "12 meses", TurquesaEscuro),
            (N(valorMax), $"Pico em {MesesNome[mesMax]}", $"+{N(valorMax - media, 0)} face à média", Laranja),
            (N(d.Logistica.DiasComIntervencoes), "Dias no terreno", $"{N(d.Logistica.Deslocacoes)} deslocações", Navy));

        col.Item().ShowEntire().Column(c =>
        {
            Subtitulo(c, "Evolução mensal");
            Grafico(c, 175, (w, h) => GraficosSvg.Colunas(w, h, MesesCurto, di.PorMes, Azul, Turquesa,
                limiteMedia: meses, rotuloMedia: "Média mensal",
                serieComparacao: di.PorMesAnoAnterior, rotuloComparacao: di.PorMesAnoAnterior != null ? $"--- {d.Ano - 1}" : null));
            Legenda(c, $"Figura 2 — Intervenções por mês; a linha tracejada indica a média mensal de {d.Ano}.");
        });

        var ferias = di.PorMes[6] + di.PorMes[7];
        var primeiroSemestre = di.PorMes.Take(6).Sum();
        var segundoSemestre = di.PorMes.Skip(6).Sum();
        var texto = $"O volume de trabalho acompanhou de perto o calendário escolar. {char.ToUpper(MesesNome[mesMax][0])}{MesesNome[mesMax][1..]} " +
                    $"registou o máximo do ano ({N(valorMax)} intervenções, {Pct(valorMax, di.Total)} do total)";
        texto += mesMax == 8
            ? ", concentrando a preparação das salas, a reposição de equipamento e o apoio ao arranque do ano letivo. "
            : ". ";
        if (mesesAtivos.Count > 1)
            texto += $"O mês mais calmo foi {MesesNome[iMin]}, com {N(vMin)} intervenções. ";
        if (meses >= 8)
            texto += $"Os meses de férias letivas (julho e agosto) somaram apenas {N(ferias)} intervenções ({Pct(ferias, di.Total)}), " +
                     (d.ApenasEscolas
                         ? "período habitualmente aproveitado para a preparação de equipamento e das salas para o novo ano letivo. "
                         : "período habitualmente aproveitado para trabalho interno, preparação de equipamento e atividades da DISIA. ");
        if (meses == 12)
            texto += $"No conjunto, o primeiro semestre reuniu {N(primeiroSemestre)} intervenções e o segundo {N(segundoSemestre)}.";
        Paragrafo(col, texto);

        if (di.TotalAnoAnterior is { } anterior && anterior > 0)
        {
            var variacao = 100.0 * (di.Total - anterior) / anterior;
            Destaque(col, "Comparação com o ano anterior",
                $"Em {d.Ano} realizaram-se {N(di.Total)} intervenções, contra {N(anterior)} em {d.Ano - 1} — uma variação de " +
                $"{(variacao >= 0 ? "+" : "")}{N(variacao, 1)}%.", variacao >= 0 ? Verde : Laranja, variacao >= 0 ? "#ECFDF5" : "#FFFBEB");
        }

        // Ritmo semanal + estado
        col.Item().PaddingTop(4).ShowEntire().Row(row =>
        {
            row.RelativeItem().Element(c => Painel(c, "Intervenções por dia da semana", p =>
            {
                p.Item().Height(130).Svg(size => GraficosSvg.Colunas(size.Width, size.Height, DiasSemana, di.PorDiaSemana,
                    AzulMedio, Turquesa, mostrarMedia: false));
            }));
            row.ConstantItem(10);
            row.RelativeItem().Element(c => Painel(c, "Estado das intervenções", p =>
            {
                var fatias = new List<(string, int, string)>
                {
                    ("Fechadas", di.Fechadas, Verde),
                    ("Em progresso", di.EmProgresso, Laranja),
                    ("Em espera", di.EmEspera, "#94A3B8"),
                    ("Pendentes", di.Pendentes, Vermelho),
                };
                p.Item().Height(130).Svg(size => GraficosSvg.Donut(size.Width, size.Height, fatias, Pct(di.Fechadas, di.Total), "fechadas"));
            }));
        });
        Legenda(col, "Figura 3 — Distribuição pelos dias úteis e estado final das intervenções.");

        var diaMax = Array.IndexOf(di.PorDiaSemana, di.PorDiaSemana.Max());
        var diaMin = Array.IndexOf(di.PorDiaSemana, di.PorDiaSemana.Min());
        var textoSemana = $"{DiasSemana[diaMax]}-feira foi o dia com mais intervenções ({N(di.PorDiaSemana[diaMax])}, " +
                          $"{Pct(di.PorDiaSemana[diaMax], di.Total)}) e {DiasSemana[diaMin].ToLower(Pt)}-feira o mais calmo " +
                          $"({N(di.PorDiaSemana[diaMin])}). ";
        textoSemana += di.FimDeSemana > 0
            ? $"Registaram-se ainda {N(di.FimDeSemana)} intervenções ao fim de semana. "
            : "Todo o trabalho decorreu em dias úteis. ";
        textoSemana += di.Fechadas == di.Total
            ? "A totalidade das intervenções ficou fechada, sem casos por resolver no final do período."
            : $"{Pct(di.Fechadas, di.Total)} das intervenções ficaram fechadas.";
        Paragrafo(col, textoSemana);

        // Cobertura da rede escolar
        var cobertura = d.Escolas.TotalAtivas > 0 ? 100.0 * d.Escolas.Intervencionadas / d.Escolas.TotalAtivas : 0;
        col.Item().ShowEntire().Column(bloco =>
        {
            Subtitulo(bloco, "Cobertura da rede escolar");
            bloco.Item().Row(row =>
            {
                row.ConstantItem(120).Column(c =>
                {
                    c.Item().Height(110).Svg(size => GraficosSvg.AnelProgresso(Math.Min(size.Width, size.Height), cobertura, TurquesaEscuro, "da rede apoiada"));
                    c.Item().PaddingTop(4).AlignCenter().Text($"{N(d.Escolas.Intervencionadas)} de {N(d.Escolas.TotalAtivas)} estabelecimentos")
                        .FontSize(7.5f).FontColor(TextoSuave);
                });
                row.ConstantItem(14);
                row.RelativeItem().Table(t =>
                {
                    t.ColumnsDefinition(c =>
                    {
                        c.RelativeColumn(2.4f);
                        c.RelativeColumn();
                        c.RelativeColumn(1.2f);
                        c.RelativeColumn();
                        c.RelativeColumn(1.1f);
                    });
                    t.Header(h =>
                    {
                        foreach (var titulo in new[] { "Tipo de estabelecimento", "Ativos", "Apoiados", "Cobertura", "Intervenções" })
                            h.Cell().Element(CelulaCabecalho).Text(titulo).FontSize(7.5f).Bold().FontColor(Colors.White);
                    });
                    var linha = 0;
                    foreach (var tipo in d.Escolas.PorTipo)
                    {
                        var l = linha++;
                        t.Cell().Element(c => CelulaDados(c, l)).Text(tipo.Tipo).FontSize(8).Bold().FontColor(Navy);
                        t.Cell().Element(c => CelulaDados(c, l)).AlignCenter().Text(N(tipo.Total)).FontSize(8);
                        t.Cell().Element(c => CelulaDados(c, l)).AlignCenter().Text(N(tipo.Intervencionadas)).FontSize(8);
                        t.Cell().Element(c => CelulaDados(c, l)).AlignCenter().Text(Pct(tipo.Intervencionadas, tipo.Total)).FontSize(8).Bold()
                            .FontColor(tipo.Total > 0 && tipo.Intervencionadas * 2 >= tipo.Total ? Verde : Laranja);
                        t.Cell().Element(c => CelulaDados(c, l)).AlignCenter().Text(N(tipo.Intervencoes)).FontSize(8);
                    }
                });
            });
        });
        Legenda(col, "Figura 4 — Escolas e jardins de infância com pelo menos uma intervenção no ano, por tipo de estabelecimento.");

        var semIntervencao = d.Escolas.TotalAtivas - d.Escolas.Intervencionadas;
        var tipoMaisApoiado = d.Escolas.PorTipo.Where(t => t.Total >= 3).OrderByDescending(t => (double)t.Intervencionadas / t.Total).FirstOrDefault();
        var textoCobertura = $"Ao longo do ano foram apoiados {N(d.Escolas.Intervencionadas)} dos {N(d.Escolas.TotalAtivas)} estabelecimentos " +
                             $"ativos ({N(cobertura)}%). ";
        if (tipoMaisApoiado != null)
            textoCobertura += $"A cobertura foi mais elevada nas escolas do tipo \"{tipoMaisApoiado.Tipo}\" " +
                              $"({Pct(tipoMaisApoiado.Intervencionadas, tipoMaisApoiado.Total)}). ";
        if (semIntervencao > 0)
        {
            textoCobertura += $"Os restantes {N(semIntervencao)} estabelecimentos não necessitaram de qualquer intervenção no período";
            var tipoMaisSemApoio = d.Escolas.PorTipo
                .Select(t => (t.Tipo, Sem: t.Total - t.Intervencionadas))
                .OrderByDescending(t => t.Sem).First();
            textoCobertura += tipoMaisSemApoio.Sem * 2 > semIntervencao
                ? $", na sua maioria do tipo \"{tipoMaisSemApoio.Tipo}\" ({N(tipoMaisSemApoio.Sem)})."
                : ".";
        }
        Paragrafo(col, textoCobertura);

        if (di.ComPedidoOrigem > 0 || di.ComSuporteSiga > 0)
        {
            var partes = new List<string>();
            if (di.ComPedidoOrigem > 0)
                partes.Add($"{N(di.ComPedidoOrigem)} intervenções ({Pct(di.ComPedidoOrigem, di.Total)}) tiveram origem num pedido de intervenção registado");
            if (di.ComSuporteSiga > 0)
                partes.Add($"{N(di.ComSuporteSiga)} ({Pct(di.ComSuporteSiga, di.Total)}) têm associado um número de suporte da plataforma SIGA");
            Destaque(col, "Rastreabilidade",
                $"{ListaNatural(partes)}. Esta ligação entre o pedido, a intervenção e o registo na plataforma garante o " +
                "acompanhamento de cada caso do início ao fim.", TurquesaEscuro, "#ECFEFF");
        }
    }

    // =========================================================================================
    // 03 — Agrupamentos
    // =========================================================================================

    private static void ComporAgrupamentos(ColumnDescriptor col, RelatorioAnualDados d)
    {
        AberturaCapitulo(col, SecAgrupamentos, NumeroCapitulo(d, SecAgrupamentos), "Análise por Agrupamento",
            "A rede escolar do concelho está organizada em agrupamentos de escolas. Analisar o apoio prestado a cada " +
            "um permite perceber onde se concentrou o esforço, que parte das escolas de cada agrupamento foi apoiada e " +
            "em que meses a procura foi maior.");

        var agr = d.Agrupamentos.Where(a => a.Intervencoes > 0 || a.EscolasNoAgrupamento > 0).ToList();
        var total = d.Intervencoes.Total;
        if (total == 0 || agr.Count == 0)
        {
            SemRegistos(col, "Sem intervenções por agrupamento neste ano.");
            return;
        }

        var paleta = new[] { Azul, AzulMedio, TurquesaEscuro, Turquesa, "#5DADE2", "#7FB3D5", "#94A3B8", "#A5B4C4", "#B8C4D0" };
        var itens = agr.Select(a => (Titulo(a.Nome), a.Intervencoes)).ToList();
        var cores = agr.Select((_, i) => paleta[Math.Min(i, paleta.Length - 1)]).ToList();
        col.Item().ShowEntire().Column(c =>
        {
            Subtitulo(c, "Intervenções por agrupamento");
            c.Item().Height(GraficosSvg.AlturaBarrasHorizontais(itens.Count, 21))
                .Svg(size => GraficosSvg.BarrasHorizontais(size.Width, itens, Azul, cores, larguraRotulo: 170, alturaLinha: 21, total: total));
            Legenda(c, "Figura 5 — Número de intervenções por agrupamento e peso no total do ano.");
        });

        col.Item().ShowEntire().Table(t =>
        {
            t.ColumnsDefinition(c =>
            {
                c.ConstantColumn(38);
                c.RelativeColumn(3f);
                c.RelativeColumn(1.1f);
                c.RelativeColumn(1f);
                c.RelativeColumn(1.5f);
                c.RelativeColumn(1.2f);
                c.RelativeColumn(1.4f);
            });
            t.Header(h =>
            {
                foreach (var titulo in new[] { "Sigla", "Agrupamento", "Interv.", "% total", "Escolas apoiadas", "Cobertura", "Interv./escola" })
                    h.Cell().Element(CelulaCabecalho).Text(titulo).FontSize(7.5f).Bold().FontColor(Colors.White);
            });
            var linha = 0;
            foreach (var a in agr)
            {
                var l = linha++;
                t.Cell().Element(c => CelulaDados(c, l)).Text(a.Abreviatura).FontSize(8).Bold().FontColor(Azul);
                t.Cell().Element(c => CelulaDados(c, l)).Text(Titulo(a.Nome)).FontSize(8).FontColor(Navy);
                t.Cell().Element(c => CelulaDados(c, l)).AlignCenter().Text(N(a.Intervencoes)).FontSize(8).Bold();
                t.Cell().Element(c => CelulaDados(c, l)).AlignCenter().Text(Pct(a.Intervencoes, total, 1)).FontSize(8);
                t.Cell().Element(c => CelulaDados(c, l)).AlignCenter().Text($"{N(a.EscolasIntervencionadas)} de {N(a.EscolasNoAgrupamento)}").FontSize(8);
                t.Cell().Element(c => CelulaDados(c, l)).AlignCenter().Text(a.EscolasNoAgrupamento > 0 ? Pct(a.EscolasIntervencionadas, a.EscolasNoAgrupamento) : "—")
                    .FontSize(8).Bold().FontColor(a.EscolasNoAgrupamento > 0 && a.EscolasIntervencionadas * 2 >= a.EscolasNoAgrupamento ? Verde : Laranja);
                t.Cell().Element(c => CelulaDados(c, l)).AlignCenter()
                    .Text(a.EscolasIntervencionadas > 0 ? N((double)a.Intervencoes / a.EscolasIntervencionadas, 1) : "—").FontSize(8);
            }
        });
        Legenda(col, "Tabela 1 — Indicadores por agrupamento. Cobertura = escolas apoiadas / escolas do agrupamento.");

        var top = agr[0];
        var top2 = agr.Take(2).Sum(a => a.Intervencoes);
        var maiorCobertura = agr.Where(a => a.EscolasNoAgrupamento >= 3)
            .OrderByDescending(a => (double)a.EscolasIntervencionadas / a.EscolasNoAgrupamento).FirstOrDefault();
        var maiorIntensidade = agr.Where(a => a.EscolasIntervencionadas > 0)
            .OrderByDescending(a => (double)a.Intervencoes / a.EscolasIntervencionadas).First();
        var texto = $"O Agrupamento {Titulo(top.Nome)} destacou-se claramente, com {N(top.Intervencoes)} intervenções " +
                    $"({Pct(top.Intervencoes, total)} do total)";
        if (agr.Count > 1)
            texto += $"; em conjunto com o Agrupamento {Titulo(agr[1].Nome)}, reúne {Pct(top2, total)} de todo o trabalho realizado. ";
        else texto += ". ";
        if (maiorCobertura != null)
            texto += $"A cobertura mais elevada verificou-se no Agrupamento {Titulo(maiorCobertura.Nome)}, onde " +
                     $"{N(maiorCobertura.EscolasIntervencionadas)} das {N(maiorCobertura.EscolasNoAgrupamento)} escolas receberam apoio " +
                     $"({Pct(maiorCobertura.EscolasIntervencionadas, maiorCobertura.EscolasNoAgrupamento)}). ";
        texto += $"Em intensidade, o Agrupamento {Titulo(maiorIntensidade.Nome)} registou a média mais alta de intervenções por " +
                 $"escola apoiada ({N((double)maiorIntensidade.Intervencoes / maiorIntensidade.EscolasIntervencionadas, 1)}), " +
                 "o que pode indicar escolas com mais equipamento ou com necessidades recorrentes.";
        Paragrafo(col, texto);

        var linhas = agr.Where(a => a.Intervencoes > 0).ToList();
        var ativas = Enumerable.Range(0, 12).Select(m => m < MesesConsiderados(d)).ToList();
        col.Item().ShowEntire().Column(c =>
        {
            Subtitulo(c, "Sazonalidade por agrupamento");
            c.Item().Height(GraficosSvg.AlturaMapaCalor(linhas.Count, 20))
                .Svg(size => GraficosSvg.MapaCalor(size.Width, linhas.Select(a => a.Abreviatura).ToList(), MesesCurto,
                    linhas.Select(a => (IReadOnlyList<int>)a.PorMes).ToList(), Azul, 50, 20, colunasAtivas: ativas));
            Legenda(c, "Figura 6 — Intervenções por agrupamento e por mês (quanto mais escura a célula, maior o número de intervenções).");
        });

        var picos = linhas.Select(a => (a, Maximo(a.PorMes))).Where(x => x.Item2.Valor > 0).ToList();
        var mesComum = picos.GroupBy(x => x.Item2.Mes).OrderByDescending(g => g.Count()).First();
        Paragrafo(col,
            $"O mapa mostra que a procura não foi uniforme ao longo do ano: em {N(mesComum.Count())} dos {N(picos.Count)} agrupamentos, " +
            $"o mês com mais intervenções foi {MesesNome[mesComum.Key]}. Esta leitura ajuda a antecipar os períodos de maior " +
            "pressão e a planear a disponibilidade da equipa e do equipamento de substituição.");
    }

    // =========================================================================================
    // 04 — Tipologia
    // =========================================================================================

    private static void ComporTipologia(ColumnDescriptor col, RelatorioAnualDados d)
    {
        AberturaCapitulo(col, SecTipologia, NumeroCapitulo(d, SecTipologia), "Tipologia das Intervenções",
            "Cada intervenção é classificada pelas áreas técnicas envolvidas — hardware, redes e comunicações, " +
            "software, VPN e audiovisual, entre outras. Como uma mesma deslocação pode resolver problemas de várias " +
            "áreas, o total por área pode ser superior ao número de intervenções.");

        var cats = d.Categorias;
        var total = d.Intervencoes.Total;
        if (cats.Count == 0 || total == 0)
        {
            SemRegistos(col, "Sem intervenções classificadas por área técnica neste ano.");
            return;
        }

        var somaAreas = cats.Sum(c => c.Total);
        col.Item().ShowEntire().Row(row =>
        {
            row.RelativeItem(1.15f).Element(c => Painel(c, "Peso de cada área técnica", p =>
            {
                p.Item().Height(150).Svg(size => GraficosSvg.Donut(size.Width, size.Height,
                    cats.Select(x => (x.Nome, x.Total, x.CorHex)).ToList(), N(somaAreas), "áreas"));
            }));
            row.ConstantItem(10);
            row.RelativeItem().Element(c => Painel(c, "Presença nas intervenções", p =>
            {
                foreach (var cat in cats)
                {
                    var pct = 100.0 * cat.Total / total;
                    p.Item().PaddingBottom(7).Column(cc =>
                    {
                        cc.Item().Row(r =>
                        {
                            r.RelativeItem().Text(cat.Nome).FontSize(8).FontColor(Navy).Bold();
                            r.AutoItem().Text($"{N(pct)}%").FontSize(8).Bold().FontColor(cat.CorHex);
                        });
                        cc.Item().PaddingTop(2).Height(6).Svg(size =>
                            $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{GraficosSvg.F(size.Width)}\" height=\"6\">" +
                            $"<rect x=\"0\" y=\"0\" width=\"{GraficosSvg.F(size.Width)}\" height=\"6\" rx=\"3\" fill=\"#F1F5F9\" />" +
                            $"<rect x=\"0\" y=\"0\" width=\"{GraficosSvg.F(Math.Max(4, size.Width * pct / 100))}\" height=\"6\" rx=\"3\" fill=\"{cat.CorHex}\" /></svg>");
                    });
                }
                p.Item().PaddingTop(2).Text("% das intervenções em que a área esteve presente").FontSize(6.5f).Italic().FontColor(TextoSuave);
            }));
        });
        Legenda(col, "Figura 7 — Distribuição das áreas técnicas intervencionadas.");

        var principal = cats[0];
        var mediaAreas = (double)d.Intervencoes.TotalAreasIntervencionadas / total;
        var texto = $"{principal.Nome} foi a área com maior peso, presente em {N(principal.Total)} intervenções " +
                    $"({Pct(principal.Total, total)} do total)";
        if (cats.Count > 1)
            texto += $", seguida de {cats[1].Nome} ({N(cats[1].Total)})" + (cats.Count > 2 ? $" e {cats[2].Nome} ({N(cats[2].Total)})" : "");
        texto += $". Em média, cada intervenção envolveu {N(mediaAreas, 2)} áreas técnicas";
        texto += mediaAreas > 1.05
            ? ", o que mostra que muitas deslocações resolvem problemas de natureza diferente numa só visita, otimizando o tempo da equipa."
            : ", ou seja, as intervenções foram, na sua grande maioria, dirigidas a um único tipo de problema.";
        Paragrafo(col, texto);

        col.Item().ShowEntire().Column(c =>
        {
            Subtitulo(c, "Evolução mensal por área técnica");
            c.Item().Height(190).Svg(size => GraficosSvg.ColunasEmpilhadas(size.Width, size.Height, MesesCurto,
                cats.Select(x => (x.Nome, x.CorHex, (IReadOnlyList<int>)x.PorMes)).ToList()));
            Legenda(c, "Figura 8 — Intervenções por mês e área técnica.");
        });

        var agr = d.Agrupamentos.Where(a => a.Intervencoes > 0).ToList();
        col.Item().ShowEntire().Column(c =>
        {
            Subtitulo(c, "Áreas técnicas por agrupamento");
            c.Item().Height(GraficosSvg.AlturaMapaCalor(agr.Count, 20))
                .Svg(size => GraficosSvg.MapaCalor(size.Width, agr.Select(a => a.Abreviatura).ToList(),
                    cats.Select(x => x.Nome).ToList(), agr.Select(a => (IReadOnlyList<int>)a.PorCategoria).ToList(),
                    TurquesaEscuro, 50, 20, totalLinha: false));
            Legenda(c, "Figura 9 — Número de intervenções por área técnica em cada agrupamento.");
        });

        // Área predominante por agrupamento, quando difere da predominante global
        var diferentes = agr.Where(a => a.PorCategoria.Length == cats.Count && a.PorCategoria.Max() > 0
                                        && Array.IndexOf(a.PorCategoria, a.PorCategoria.Max()) != 0)
            .Select(a => $"{a.Abreviatura} ({cats[Array.IndexOf(a.PorCategoria, a.PorCategoria.Max())].Nome})")
            .ToList();
        Paragrafo(col, diferentes.Count == 0
            ? $"{principal.Nome} foi a área predominante em todos os agrupamentos, o que aponta para uma necessidade transversal de " +
              "manutenção e renovação nessa área."
            : $"Embora {principal.Nome} seja a área predominante no conjunto do concelho, alguns agrupamentos apresentam um perfil " +
              $"diferente: {ListaNatural(diferentes)}. Este cruzamento permite adequar o tipo de apoio e de equipamento a cada realidade.");
    }

    // =========================================================================================
    // 05 — Escolas
    // =========================================================================================

    private static void ComporEscolas(ColumnDescriptor col, RelatorioAnualDados d)
    {
        AberturaCapitulo(col, SecEscolas, NumeroCapitulo(d, SecEscolas), "Escolas com Maior Necessidade de Apoio",
            "Identificar as escolas que mais solicitaram apoio ajuda a perceber onde estão os problemas recorrentes — " +
            "equipamento envelhecido, infraestrutura de rede, ou maior número de salas e utilizadores — e a definir " +
            "prioridades de investimento.");

        var top = d.TopEscolas;
        var total = d.Intervencoes.Total;
        if (top.Count == 0)
        {
            SemRegistos(col, "Sem intervenções registadas neste ano.");
            return;
        }

        var maximo = top.Max(e => e.Intervencoes);
        col.Item().ShowEntire().Column(bloco =>
        {
        Subtitulo(bloco, "As 10 escolas mais intervencionadas");
        bloco.Item().Table(t =>
        {
            t.ColumnsDefinition(c =>
            {
                c.ConstantColumn(22);
                c.RelativeColumn(3.4f);
                c.RelativeColumn(0.9f);
                c.RelativeColumn(2.4f);
                c.RelativeColumn(1.8f);
                c.RelativeColumn(1.2f);
            });
            t.Header(h =>
            {
                foreach (var titulo in new[] { "#", "Escola", "Agrup.", "Intervenções", "Área principal", "Última" })
                    h.Cell().Element(CelulaCabecalho).Text(titulo).FontSize(7.5f).Bold().FontColor(Colors.White);
            });
            for (var i = 0; i < top.Count; i++)
            {
                var e = top[i];
                var l = i;
                t.Cell().Element(c => CelulaDados(c, l)).AlignCenter().Text((i + 1).ToString()).FontSize(8.5f).Bold().FontColor(i < 3 ? Turquesa : TextoSuave);
                t.Cell().Element(c => CelulaDados(c, l)).Text(e.Nome).FontSize(8).FontColor(Navy).Bold();
                t.Cell().Element(c => CelulaDados(c, l)).AlignCenter().Text(e.Agrupamento).FontSize(8);
                t.Cell().Element(c => CelulaDados(c, l)).Row(r =>
                {
                    r.ConstantItem(18).AlignRight().PaddingRight(4).Text(N(e.Intervencoes)).FontSize(8).Bold().FontColor(Azul);
                    r.RelativeItem().AlignMiddle().Height(7).Svg(size =>
                        $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{GraficosSvg.F(size.Width)}\" height=\"7\">" +
                        $"<rect x=\"0\" y=\"0\" width=\"{GraficosSvg.F(Math.Max(3, size.Width * e.Intervencoes / maximo))}\" height=\"7\" rx=\"3\" fill=\"{(l < 3 ? Turquesa : AzulMedio)}\" /></svg>");
                });
                t.Cell().Element(c => CelulaDados(c, l)).Text(e.CategoriaPrincipal).FontSize(7.5f);
                t.Cell().Element(c => CelulaDados(c, l)).AlignCenter().Text(e.UltimaIntervencao?.ToString("dd/MM", Pt) ?? "—").FontSize(7.5f).FontColor(TextoSuave);
            }
        });
        Legenda(bloco, "Tabela 2 — Escolas com mais intervenções no ano, agrupamento, área técnica predominante e data da última intervenção.");
        });

        var somaTop = top.Sum(e => e.Intervencoes);
        var apoiadas = d.Escolas.Intervencionadas;
        Paragrafo(col,
            $"As dez escolas mais intervencionadas concentraram {N(somaTop)} intervenções, ou seja, {Pct(somaTop, total)} do total — " +
            $"apesar de representarem apenas {Pct(Math.Min(10, apoiadas), apoiadas)} das escolas apoiadas. " +
            $"A {top[0].Nome} lidera, com {N(top[0].Intervencoes)} intervenções, maioritariamente na área de {top[0].CategoriaPrincipal}.");

        var dist = d.Escolas.DistribuicaoPorEscola;
        col.Item().ShowEntire().Column(c =>
        {
            Subtitulo(c, "Frequência do apoio por escola");
            c.Item().Height(GraficosSvg.AlturaBarrasHorizontais(dist.Count, 21)).Svg(size => GraficosSvg.BarrasHorizontais(size.Width,
                dist.Select(x => (x.Nome, x.Valor)).ToList(), TurquesaEscuro,
                new[] { "#9FD3F0", "#5DADE2", AzulMedio, Azul, Navy }, larguraRotulo: 110, alturaLinha: 21));
            Legenda(c, "Figura 10 — Número de escolas segundo o número de intervenções de que foram alvo no ano.");
        });

        var uma = dist.FirstOrDefault()?.Valor ?? 0;
        var recorrentes = dist.Skip(3).Sum(x => x.Valor);
        Destaque(col, "Leitura",
            $"{N(uma)} escolas precisaram de apoio uma única vez, o que sugere situações pontuais. " +
            $"No extremo oposto, {N(recorrentes)} escolas necessitaram de 6 ou mais intervenções — são estas as candidatas " +
            "naturais a uma análise mais aprofundada (estado da rede, idade do equipamento, formação dos utilizadores), " +
            "com o objetivo de reduzir ocorrências repetidas.", AzulMedio, FundoAzul);
    }
}
