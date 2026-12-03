using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace LeiriaDISIA.Services.RelatorioAnual;

public static partial class RelatorioAnualPdf
{
    /// <summary>Como ler a variação de um indicador: mais trabalho não é "melhor" nem "pior"
    /// (Volume); nos indicadores de desempenho, subir pode ser bom (taxa de conclusão) ou mau
    /// (tempo de resposta).</summary>
    private enum Sentido { Volume, MaiorMelhor, MenorMelhor }

    private record Indicador(string Nome, double? Atual, double? Anterior, int Casas, string Sufixo, Sentido Sentido);

    // =========================================================================================
    // Comparação com o ano anterior
    // =========================================================================================

    /// <summary>
    /// Capítulo de comparação com o ano anterior. Só existe quando há intervenções registadas nesse
    /// ano (ver <see cref="RelatorioAnualDados.AnoAnterior"/>). Os números do ano anterior são
    /// recalculados a partir dos registos da aplicação com as mesmas regras, por isso são
    /// diretamente comparáveis. Indicadores que descrevem o ESTADO ATUAL (parque de equipamento,
    /// obsolescência, sistemas operativos, pedidos em aberto) não têm histórico e ficam de fora.
    /// </summary>
    private static void ComporComparacao(ColumnDescriptor col, RelatorioAnualDados d)
    {
        var a = d.AnoAnterior!;
        var anoAnt = a.Ano;
        AberturaCapitulo(col, SecComparacao, NumeroCapitulo(d, SecComparacao), $"Comparação com {anoAnt}",
            $"Como evoluiu o trabalho de {anoAnt} para {d.Ano}? Este capítulo compara os principais indicadores dos dois anos, " +
            "calculados a partir dos registos da aplicação com exatamente as mesmas regras, para mostrar onde houve " +
            "crescimento, onde a resposta melhorou e onde é preciso reforçar a atenção.");

        var anoIncompleto = d.UltimoMesComDados is > 0 and < 12;
        if (anoIncompleto)
            Destaque(col, "Ano em curso",
                $"O ano de {d.Ano} ainda não terminou (dados até {MesesNome[d.UltimoMesComDados - 1]}), enquanto {anoAnt} está completo. " +
                $"Para uma comparação justa, a evolução mensal compara os mesmos meses; os restantes totais devem ser lidos com essa ressalva.",
                TextoSuave, Fundo);

        double Cobertura(RelatorioAnualDados x) => x.Escolas.TotalAtivas > 0 ? 100.0 * x.Escolas.Intervencionadas / x.Escolas.TotalAtivas : 0;
        double? TaxaConclusao(RelatorioAnualDados x) => x.Pedidos.Recebidos > 0 ? 100.0 * x.Pedidos.Concluidos / x.Pedidos.Recebidos : null;
        double MediaMensal(RelatorioAnualDados x) => x.Intervencoes.PorMes.Take(Math.Clamp(x.UltimoMesComDados, 1, 12)).Average();

        var indicadores = new List<Indicador>
        {
            new("Intervenções nas escolas", d.Intervencoes.Total, a.Intervencoes.Total, 0, "", Sentido.Volume),
            new("Média mensal de intervenções", MediaMensal(d), MediaMensal(a), 1, "", Sentido.Volume),
            new("Escolas e JI apoiados", d.Escolas.Intervencionadas, a.Escolas.Intervencionadas, 0, "", Sentido.Volume),
            new("Cobertura da rede escolar", Cobertura(d), Cobertura(a), 0, "%", Sentido.MaiorMelhor),
            new("Pedidos de intervenção recebidos", d.Pedidos.Recebidos, a.Pedidos.Recebidos, 0, "", Sentido.Volume),
            new("Taxa de conclusão dos pedidos", TaxaConclusao(d), TaxaConclusao(a), 0, "%", Sentido.MaiorMelhor),
            new("Tempo mediano de conclusão", d.Pedidos.TempoMedianoDias, a.Pedidos.TempoMedianoDias, 1, " dias", Sentido.MenorMelhor),
            new("Pedidos resolvidos até 7 dias", d.Pedidos.PercentagemAte7Dias, a.Pedidos.PercentagemAte7Dias, 0, "%", Sentido.MaiorMelhor),
            new("Equipamentos novos entregues", d.Equipamento.NovosEntregues, a.Equipamento.NovosEntregues, 0, "", Sentido.Volume),
            new("Equipamentos recolhidos para reparação", d.Equipamento.Recolhas, a.Equipamento.Recolhas, 0, "", Sentido.Volume),
            new("Tempo médio de reparação", d.Equipamento.TempoMedioReparacaoDias, a.Equipamento.TempoMedioReparacaoDias, 1, " dias", Sentido.MenorMelhor),
        };
        if (!d.ApenasEscolas)
            indicadores.Add(new("Atividades da DISIA", d.AtividadesDisia.Total, a.AtividadesDisia.Total, 0, "", Sentido.Volume));
        indicadores.Add(new("Operações na plataforma SIGA", d.Siga.TotalOperacoes, a.Siga.TotalOperacoes, 0, "", Sentido.Volume));
        indicadores.Add(new("Deslocações às escolas", d.Logistica.Deslocacoes, a.Logistica.Deslocacoes, 0, "", Sentido.Volume));
        indicadores.Add(new("Km percorridos (estimativa)", d.Logistica.KmEstimados, a.Logistica.KmEstimados, 0, "", Sentido.Volume));

        // ---- Tabela de indicadores ----
        col.Item().ShowEntire().Column(bloco =>
        {
            Subtitulo(bloco, "Principais indicadores");
            bloco.Item().Table(t =>
            {
                t.ColumnsDefinition(c =>
                {
                    c.RelativeColumn(3.4f);
                    c.RelativeColumn(1.2f);
                    c.RelativeColumn(1.2f);
                    c.RelativeColumn(1.6f);
                });
                t.Header(h =>
                {
                    h.Cell().Element(CelulaCabecalho).Text("Indicador").FontSize(7.5f).Bold().FontColor(Colors.White);
                    h.Cell().Element(CelulaCabecalho).AlignCenter().Text(anoAnt.ToString()).FontSize(7.5f).Bold().FontColor(Colors.White);
                    h.Cell().Element(CelulaCabecalho).AlignCenter().Text(d.Ano.ToString()).FontSize(7.5f).Bold().FontColor(Colors.White);
                    h.Cell().Element(CelulaCabecalho).AlignCenter().Text("Variação").FontSize(7.5f).Bold().FontColor(Colors.White);
                });
                for (var i = 0; i < indicadores.Count; i++)
                {
                    var ind = indicadores[i];
                    var l = i;
                    var (texto, cor) = Variacao(ind);
                    t.Cell().Element(c => CelulaDados(c, l)).Text(ind.Nome).FontSize(8).FontColor(Navy).Bold();
                    t.Cell().Element(c => CelulaDados(c, l)).AlignCenter().Text(Valor(ind.Anterior, ind.Casas, ind.Sufixo)).FontSize(8).FontColor(TextoSuave);
                    t.Cell().Element(c => CelulaDados(c, l)).AlignCenter().Text(Valor(ind.Atual, ind.Casas, ind.Sufixo)).FontSize(8).Bold().FontColor(Navy);
                    t.Cell().Element(c => CelulaDados(c, l)).AlignCenter().Text(texto).FontSize(8).Bold().FontColor(cor);
                }
            });
            Legenda(bloco, $"Tabela 3 — Indicadores de {anoAnt} e {d.Ano}. Verde: melhoria; vermelho: agravamento; azul: variação de volume de trabalho.");
        });

        Paragrafo(col, TextoComparacao(d, a, Cobertura(d), Cobertura(a)));

        // ---- Evolução mensal ----
        var mesesComparaveis = anoIncompleto ? d.UltimoMesComDados : 12;
        col.Item().ShowEntire().Column(c =>
        {
            Subtitulo(c, "Evolução mensal das intervenções");
            c.Item().Height(170).Svg(size => GraficosSvg.ColunasDuplas(size.Width, size.Height, MesesCurto,
                a.Intervencoes.PorMes, anoAnt.ToString(), "#94A3B8", d.Intervencoes.PorMes, d.Ano.ToString(), Azul));
            Legenda(c, $"Figura {(d.ApenasEscolas ? 18 : 20)} — Intervenções por mês em {anoAnt} e {d.Ano}.");
        });
        var somaAtual = d.Intervencoes.PorMes.Take(mesesComparaveis).Sum();
        var somaAnterior = a.Intervencoes.PorMes.Take(mesesComparaveis).Sum();
        var mesesCresceu = Enumerable.Range(0, mesesComparaveis).Count(m => d.Intervencoes.PorMes[m] > a.Intervencoes.PorMes[m]);
        Paragrafo(col,
            (anoIncompleto ? $"Nos mesmos meses (janeiro a {MesesNome[mesesComparaveis - 1]}), " : "Ao longo do ano, ") +
            $"realizaram-se {N(somaAtual)} intervenções em {d.Ano}, contra {N(somaAnterior)} em {anoAnt}" +
            (somaAnterior > 0 ? $" ({VariacaoPct(somaAtual, somaAnterior)})" : "") +
            $". Em {N(mesesCresceu)} de {N(mesesComparaveis)} meses, o volume de {d.Ano} foi superior ao do ano anterior.");

        // ---- Áreas técnicas ----
        var nomesCategorias = d.Categorias.Select(c => c.Nome)
            .Union(a.Categorias.Select(c => c.Nome)).ToList();
        if (nomesCategorias.Count > 0)
        {
            int TotalCat(RelatorioAnualDados x, string nome) => x.Categorias.FirstOrDefault(c => c.Nome == nome)?.Total ?? 0;
            col.Item().ShowEntire().Column(c =>
            {
                Subtitulo(c, "Áreas técnicas");
                c.Item().Height(160).Svg(size => GraficosSvg.ColunasDuplas(size.Width, size.Height, nomesCategorias,
                    nomesCategorias.Select(n => TotalCat(a, n)).ToList(), anoAnt.ToString(), "#94A3B8",
                    nomesCategorias.Select(n => TotalCat(d, n)).ToList(), d.Ano.ToString(), TurquesaEscuro));
                Legenda(c, $"Figura {(d.ApenasEscolas ? 19 : 21)} — Intervenções por área técnica em {anoAnt} e {d.Ano}.");
            });
            var maiorSubida = nomesCategorias
                .Select(n => (Nome: n, Dif: TotalCat(d, n) - TotalCat(a, n)))
                .OrderByDescending(x => x.Dif).First();
            if (maiorSubida.Dif > 0)
                Paragrafo(col, $"A área com maior crescimento foi {maiorSubida.Nome}, com mais {N(maiorSubida.Dif)} intervenções do que em {anoAnt} " +
                               $"({N(TotalCat(a, maiorSubida.Nome))} → {N(TotalCat(d, maiorSubida.Nome))}).");
        }

        // ---- Agrupamentos ----
        var agrupamentos = d.Agrupamentos.Select(x => x.Nome).Union(a.Agrupamentos.Select(x => x.Nome))
            .Select(nome => (Nome: nome,
                Sigla: d.Agrupamentos.FirstOrDefault(x => x.Nome == nome)?.Abreviatura ?? a.Agrupamentos.FirstOrDefault(x => x.Nome == nome)?.Abreviatura ?? "",
                Atual: d.Agrupamentos.FirstOrDefault(x => x.Nome == nome)?.Intervencoes ?? 0,
                Anterior: a.Agrupamentos.FirstOrDefault(x => x.Nome == nome)?.Intervencoes ?? 0))
            .Where(x => x.Atual > 0 || x.Anterior > 0)
            .OrderByDescending(x => x.Atual).ToList();
        if (agrupamentos.Count > 0)
        {
            col.Item().ShowEntire().Column(bloco =>
            {
                Subtitulo(bloco, "Intervenções por agrupamento");
                bloco.Item().Table(t =>
                {
                    t.ColumnsDefinition(c =>
                    {
                        c.ConstantColumn(40);
                        c.RelativeColumn(3f);
                        c.RelativeColumn(1f);
                        c.RelativeColumn(1f);
                        c.RelativeColumn(1.4f);
                    });
                    t.Header(h =>
                    {
                        foreach (var titulo in new[] { "Sigla", "Agrupamento", anoAnt.ToString(), d.Ano.ToString(), "Variação" })
                            h.Cell().Element(CelulaCabecalho).Text(titulo).FontSize(7.5f).Bold().FontColor(Colors.White);
                    });
                    for (var i = 0; i < agrupamentos.Count; i++)
                    {
                        var g = agrupamentos[i];
                        var l = i;
                        var (texto, cor) = Variacao(new Indicador(g.Nome, g.Atual, g.Anterior, 0, "", Sentido.Volume));
                        t.Cell().Element(c => CelulaDados(c, l)).Text(g.Sigla).FontSize(8).Bold().FontColor(Azul);
                        t.Cell().Element(c => CelulaDados(c, l)).Text(Titulo(g.Nome)).FontSize(8).FontColor(Navy);
                        t.Cell().Element(c => CelulaDados(c, l)).AlignCenter().Text(N(g.Anterior)).FontSize(8).FontColor(TextoSuave);
                        t.Cell().Element(c => CelulaDados(c, l)).AlignCenter().Text(N(g.Atual)).FontSize(8).Bold();
                        t.Cell().Element(c => CelulaDados(c, l)).AlignCenter().Text(texto).FontSize(8).Bold().FontColor(cor);
                    }
                });
                Legenda(bloco, $"Tabela 4 — Intervenções por agrupamento em {anoAnt} e {d.Ano}.");
            });
        }

        Destaque(col, "Nota sobre a comparação",
            $"Os valores de {anoAnt} são recalculados a partir dos registos atualmente existentes na aplicação. Se algum registo " +
            $"desse ano tiver sido corrigido depois da entrega do relatório anual de {anoAnt}, os números podem diferir ligeiramente " +
            "dos então apresentados. Os indicadores do parque informático não são comparados, porque descrevem a situação atual " +
            "e não existe histórico do estado do equipamento.", TextoSuave, Fundo);
    }

    private static string Valor(double? v, int casas, string sufixo) =>
        v == null ? "—" : $"{N(v.Value, casas)}{sufixo}";

    /// <summary>Texto e cor da variação de um indicador: percentagem para volumes, pontos
    /// percentuais para indicadores em %, diferença em dias para tempos.</summary>
    private static (string Texto, string Cor) Variacao(Indicador ind)
    {
        if (ind.Atual == null || ind.Anterior == null) return ("—", TextoSuave);
        var dif = ind.Atual.Value - ind.Anterior.Value;
        if (Math.Abs(dif) < Math.Pow(10, -ind.Casas) / 2) return ("sem variação", TextoSuave);

        var sinal = dif > 0 ? "+" : "-";
        string texto = ind.Sufixo switch
        {
            "%" => $"{sinal}{N(Math.Abs(dif), 0)} p.p.",
            " dias" => $"{sinal}{N(Math.Abs(dif), 1)} dias",
            _ => ind.Anterior.Value > 0
                ? $"{sinal}{N(Math.Abs(100.0 * dif / ind.Anterior.Value), 0)}%"
                : $"+{N(dif, ind.Casas)}"
        };
        var cor = ind.Sentido switch
        {
            Sentido.MaiorMelhor => dif > 0 ? Verde : Vermelho,
            Sentido.MenorMelhor => dif < 0 ? Verde : Vermelho,
            _ => AzulMedio
        };
        return (texto, cor);
    }

    private static string VariacaoPct(double atual, double anterior)
    {
        var v = 100.0 * (atual - anterior) / anterior;
        return Math.Abs(v) < 0.5 ? "praticamente o mesmo valor" : $"{(v > 0 ? "+" : "-")}{N(Math.Abs(v), 0)}%";
    }

    private static string TextoComparacao(RelatorioAnualDados d, RelatorioAnualDados a, double coberturaAtual, double coberturaAnterior)
    {
        var partes = new List<string>();
        var ti = d.Intervencoes.Total; var ta = a.Intervencoes.Total;
        partes.Add(ta > 0
            ? $"Em {d.Ano} realizaram-se {N(ti)} intervenções, contra {N(ta)} em {a.Ano} ({VariacaoPct(ti, ta)})"
            : $"Em {d.Ano} realizaram-se {N(ti)} intervenções");
        if (Math.Abs(coberturaAtual - coberturaAnterior) >= 1)
            partes.Add($"a cobertura da rede escolar {(coberturaAtual > coberturaAnterior ? "subiu" : "desceu")} de {N(coberturaAnterior)}% para {N(coberturaAtual)}%");

        var texto = string.Join(" e ", partes) + ". ";

        var mAtual = d.Pedidos.TempoMedianoDias; var mAnterior = a.Pedidos.TempoMedianoDias;
        if (mAtual != null && mAnterior != null && Math.Abs(mAtual.Value - mAnterior.Value) >= 0.1)
            texto += mAtual < mAnterior
                ? $"A capacidade de resposta melhorou: o tempo mediano de conclusão dos pedidos baixou de {N(mAnterior.Value, 1)} para {N(mAtual.Value, 1)} dias. "
                : $"O tempo mediano de conclusão dos pedidos subiu de {N(mAnterior.Value, 1)} para {N(mAtual.Value, 1)} dias, um indicador a acompanhar. ";

        var rAtual = d.Equipamento.TempoMedioReparacaoDias; var rAnterior = a.Equipamento.TempoMedioReparacaoDias;
        if (rAtual != null && rAnterior != null && Math.Abs(rAtual.Value - rAnterior.Value) >= 0.1)
            texto += rAtual < rAnterior
                ? $"As reparações em oficina ficaram mais rápidas ({N(rAnterior.Value, 1)} → {N(rAtual.Value, 1)} dias até à devolução). "
                : $"As reparações demoraram, em média, mais tempo ({N(rAnterior.Value, 1)} → {N(rAtual.Value, 1)} dias até à devolução). ";
        return texto.Trim();
    }
}
