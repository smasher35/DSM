using LeiriaDISIA.Services.RelatorioAnual;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using static LeiriaDISIA.Services.RelatorioAnual.RelatorioAnualPdf;

namespace LeiriaDISIA.Services.RelatorioMensal;

public static partial class RelatorioMensalPdf
{
    // =========================================================================================
    // 02 — Intervenções nas escolas
    // =========================================================================================

    private static void ComporIntervencoes(ColumnDescriptor col, DadosRelatorioMensal d)
    {
        AberturaCapitulo(col, SecIntervencoes, Numero(d, SecIntervencoes), "Intervenções nas Escolas",
            $"Asseguro o suporte informático a todas as escolas e jardins de infância do concelho de Leiria — " +
            $"{N(d.TotalEdificios)} edifícios escolares distribuídos por {N(d.TotalAgrupamentos)} agrupamentos de escolas. " +
            "As intervenções incidem sobretudo na resolução de anomalias e na manutenção dos sistemas informáticos " +
            "(formatação e reinstalação de equipamentos, reposição de software, substituição e reparação de componentes), " +
            "na configuração de equipamentos de rede e de ligações VPN para acesso das assistentes operacionais à rede do " +
            "Município, e na instalação, configuração e suporte de equipamentos audiovisuais.");

        if (d.Intervencoes == 0)
        {
            SemRegistos(col, "Não foram registadas intervenções nas escolas neste mês.");
            return;
        }

        // ---- Mapa ----
        var freguesias = FreguesiasComValores(d, p => p.IntervencoesMes);
        col.Item().ShowEntire().Column(bloco =>
        {
            Subtitulo(bloco, "Onde estivemos este mês");
            bloco.Item().Height(330).Layers(l =>
            {
                l.Layer().Svg(size => GraficosSvg.Cartao(size.Width, size.Height, "#FFFFFF", Contorno));
                l.PrimaryLayer().Padding(6).Svg(size => GraficosSvg.MapaConcelho(size.Width, size.Height, freguesias,
                    PontosMapa(d, p => p.IntervencoesMes), Azul, CorPontos, true, "intervenções por freguesia"));
            });
            Legenda(bloco, $"Figura 2 — Intervenções de {MesAno(d)} por freguesia do concelho. Cada círculo é uma escola apoiada " +
                           "(o tamanho e o número indicam as intervenções); os pontos cinzentos são as restantes escolas.");
        });
        Paragrafo(col, TextoMapa(d, freguesias, p => p.IntervencoesMes, "este mês"));

        // ---- Agrupamentos ----
        var comDados = d.Agrupamentos.Where(a => a.Total > 0).ToList();
        col.Item().ShowEntire().Column(bloco =>
        {
            Subtitulo(bloco, "Intervenções por agrupamento");
            bloco.Item().Height(GraficosSvg.AlturaBarrasHorizontais(comDados.Count, 21)).Svg(size =>
                GraficosSvg.BarrasHorizontais(size.Width, comDados.Select(a => (a.Nome, a.Total)).ToList(), Azul,
                    comDados.Select((a, i) => i == 0 ? Navy : AzulMedio).ToList(), larguraRotulo: 210, alturaLinha: 21));
            Legenda(bloco, "Figura 3 — Intervenções por agrupamento de escolas, no mês (e peso no total).");
        });

        col.Item().ShowEntire().Column(bloco =>
        {
            bloco.Item().Table(t =>
            {
                t.ColumnsDefinition(c =>
                {
                    c.RelativeColumn(1.1f);
                    c.RelativeColumn(1.1f);
                    c.RelativeColumn(1.5f);
                    c.RelativeColumn(1);
                    c.RelativeColumn(1);
                    c.RelativeColumn(1.1f);
                    c.RelativeColumn(1);
                });
                t.Header(h =>
                {
                    foreach (var cab in new[] { "Agrupamento", "Intervenções", "Escolas apoiadas", "Fechadas", "Pendentes", "Em progresso", "Em espera" })
                        h.Cell().Element(CelulaCabecalho).AlignCenter().Text(cab).FontSize(7.2f).Bold().FontColor(Colors.White);
                });
                for (var i = 0; i < comDados.Count; i++)
                {
                    var a = comDados[i];
                    var n = i;
                    t.Cell().Element(c => CelulaDados(c, n)).AlignCenter().Text(a.Abreviatura).FontSize(8).Bold().FontColor(Azul);
                    t.Cell().Element(c => CelulaDados(c, n)).AlignCenter().Text(N(a.Total)).FontSize(8).Bold().FontColor(Navy);
                    t.Cell().Element(c => CelulaDados(c, n)).AlignCenter()
                        .Text(a.EscolasNoAgrupamento > 0 ? $"{N(a.EscolasApoiadas)} de {N(a.EscolasNoAgrupamento)}" : N(a.EscolasApoiadas)).FontSize(8);
                    t.Cell().Element(c => CelulaDados(c, n)).AlignCenter().Text(N(a.Fechadas)).FontSize(8).FontColor(Verde);
                    t.Cell().Element(c => CelulaDados(c, n)).AlignCenter().Text(N(a.Pendentes)).FontSize(8).FontColor(a.Pendentes > 0 ? Vermelho : TextoSuave);
                    t.Cell().Element(c => CelulaDados(c, n)).AlignCenter().Text(N(a.EmProgresso)).FontSize(8).FontColor(a.EmProgresso > 0 ? Laranja : TextoSuave);
                    t.Cell().Element(c => CelulaDados(c, n)).AlignCenter().Text(N(a.EmEspera)).FontSize(8).FontColor(TextoSuave);
                }
            });
            Legenda(bloco, "Tabela 2 — Intervenções por agrupamento e estado; escolas apoiadas face ao total de escolas de cada agrupamento.");
        });

        // ---- Tipologia ----
        if (d.Categorias.Count > 0)
        {
            col.Item().ShowEntire().Column(bloco =>
            {
                Subtitulo(bloco, "Áreas de intervenção");
                bloco.Item().Row(row =>
                {
                    row.RelativeItem(1.05f).Element(c => Painel(c, "Peso de cada área", p =>
                        p.Item().Height(122).Svg(size => GraficosSvg.Donut(size.Width, size.Height,
                            d.Categorias.Select(x => (x.Nome, x.Valor, x.CorHex)).ToList(), N(d.Categorias.Sum(x => x.Valor)), "intervenções"))));
                    row.ConstantItem(10);
                    var agrupamentosMapa = comDados.ToList();
                    row.RelativeItem(1.25f).Element(c => Painel(c, "Áreas por agrupamento", p =>
                        p.Item().Height(GraficosSvg.AlturaMapaCalor(agrupamentosMapa.Count, 17)).Svg(size =>
                            GraficosSvg.MapaCalor(size.Width, agrupamentosMapa.Select(a => a.Abreviatura).ToList(),
                                d.Categorias.Select(x => AbreviarCategoria(x.Nome)).ToList(),
                                agrupamentosMapa.Select(a => (IReadOnlyList<int>)a.PorCategoria).ToList(), Azul, 40, 17, totalLinha: false))));
                });
                Legenda(bloco, "Figura 4 — Áreas de intervenção (cores da aplicação) e cruzamento com os agrupamentos.");
            });
            Paragrafo(col, TextoCategorias(d));
        }

        // ---- Escolas apoiadas ----
        if (d.EscolasDoMes.Count > 0)
        {
            col.Item().ShowEntire().Column(bloco =>
            {
                Subtitulo(bloco, "Escolas apoiadas no mês");
                Paragrafo(bloco, $"{Plural(d.EscolasDoMes.Count, "escola ou jardim de infância recebeu", "escolas e jardins de infância receberam")} " +
                                 "pelo menos uma intervenção. A tabela ordena-as pelo número de intervenções e indica as áreas trabalhadas.");
            });
            col.Item().Table(t =>
            {
                t.ColumnsDefinition(c =>
                {
                    c.ConstantColumn(26);
                    c.RelativeColumn(3.3f);
                    c.RelativeColumn(0.8f);
                    c.RelativeColumn(0.8f);
                    c.RelativeColumn(2.8f);
                    c.RelativeColumn(0.9f);
                });
                t.Header(h =>
                {
                    foreach (var (cab, centro) in new[] { ("#", true), ("Escola", false), ("Agrup.", true), ("Interv.", true), ("Áreas", false), ("Última", true) })
                    {
                        var cel = h.Cell().Element(CelulaCabecalho);
                        (centro ? cel.AlignCenter() : cel).Text(cab).FontSize(7.2f).Bold().FontColor(Colors.White);
                    }
                });
                for (var i = 0; i < d.EscolasDoMes.Count; i++)
                {
                    var e = d.EscolasDoMes[i];
                    var n = i;
                    t.Cell().Element(c => CelulaDados(c, n)).AlignCenter().Text((i + 1).ToString()).FontSize(7).FontColor(TextoSuave);
                    t.Cell().Element(c => CelulaDados(c, n)).Text(e.Nome).FontSize(7.8f).FontColor(Navy);
                    t.Cell().Element(c => CelulaDados(c, n)).AlignCenter().Text(e.Agrupamento).FontSize(7.5f).Bold().FontColor(Azul);
                    t.Cell().Element(c => CelulaDados(c, n)).AlignCenter().Text(N(e.Intervencoes)).FontSize(8).Bold();
                    t.Cell().Element(c => CelulaDados(c, n)).Text(e.Areas).FontSize(7.2f).FontColor(Texto);
                    t.Cell().Element(c => CelulaDados(c, n)).AlignCenter().Text(e.UltimaIntervencao.ToString("dd/MM")).FontSize(7.5f).FontColor(TextoSuave);
                }
            });
            Legenda(col, "Tabela 3 — Escolas e jardins de infância apoiados no mês.");
        }

        Destaque(col, "Nota",
            "Uma deslocação a uma escola conta como uma intervenção, mas pode abranger várias áreas numa só visita — por isso o " +
            "total por área de intervenção pode ser superior ao total de intervenções.", TextoSuave, Fundo, "●");
    }

    internal static string AbreviarCategoria(string nome) => nome switch
    {
        _ when nome.StartsWith("Redes", StringComparison.OrdinalIgnoreCase) => "Redes",
        _ when nome.StartsWith("Audio", StringComparison.OrdinalIgnoreCase) || nome.StartsWith("Áudio", StringComparison.OrdinalIgnoreCase) => "Audiovisual",
        _ => nome.Length > 11 ? nome[..10] + "." : nome
    };

    internal static string TextoMapa(DadosRelatorioMensal d, List<GraficosSvg.FreguesiaMapa> freguesias, Func<PontoEscola, int> valor, string periodo)
    {
        var comValor = freguesias.Where(f => f.Valor > 0).OrderByDescending(f => f.Valor).ToList();
        if (comValor.Count == 0) return "";
        var escolas = d.Pontos.Count(p => valor(p) > 0);
        var texto = $"O apoio chegou a {Plural(comValor.Count, "freguesia", "freguesias")} das {N(freguesias.Count)} do concelho " +
                    $"e a {Plural(escolas, "escola", "escolas")} com localização registada. ";
        var topo = comValor.Take(3).Select(f => $"{f.Rotulo} ({N(f.Valor)})").ToList();
        texto += comValor.Count == 1
            ? $"Todas as intervenções {periodo} foram na freguesia de {comValor[0].Rotulo}."
            : $"As freguesias com mais intervenções {periodo} foram {Juntar(topo)}.";
        return texto;
    }

    internal static string Juntar(IReadOnlyList<string> itens) =>
        itens.Count <= 1 ? string.Concat(itens) : string.Join(", ", itens.Take(itens.Count - 1)) + " e " + itens[^1];

    private static string TextoCategorias(DadosRelatorioMensal d)
    {
        var total = d.Categorias.Sum(c => c.Valor);
        var topo = d.Categorias[0];
        var texto = $"A área de {topo.Nome} foi a mais solicitada, com {N(topo.Valor)} ({Pct(topo.Valor, total)} do total)";
        if (d.Categorias.Count > 1)
            texto += $", seguida de {d.Categorias[1].Nome} ({N(d.Categorias[1].Valor)})";
        texto += ". ";
        var media = d.Intervencoes > 0 ? (double)d.AreasIntervencionadas / d.Intervencoes : 0;
        if (media >= 1.15)
            texto += $"Em média, cada intervenção abrangeu {N(media, 1)} áreas diferentes, o que mostra que uma só deslocação " +
                     "resolve frequentemente mais do que um problema.";
        return texto.Trim();
    }

    // =========================================================================================
    // 03 — Pedidos de intervenção
    // =========================================================================================

    private static void ComporPedidos(ColumnDescriptor col, DadosRelatorioMensal d)
    {
        AberturaCapitulo(col, SecPedidos, Numero(d, SecPedidos), "Pedidos de Intervenção",
            "Os pedidos de intervenção registam as necessidades comunicadas pelas escolas, na sua maioria através da plataforma " +
            "SIGA. Os tempos de conclusão excluem os períodos em que um pedido esteve «em espera» (por exemplo, a aguardar " +
            "aquisição de equipamento ou material). Este capítulo resume o relatório mensal do módulo de Pedidos.");

        Kpis(col,
            (N(d.PedidosRecebidos), "Pedidos recebidos", DetalheVariacao(d.PedidosRecebidos, d.PedidosMesAnterior), Azul),
            (N(d.PedidosConcluidosNoMes), "Pedidos concluídos no mês",
                d.ResumoPedidos is { ConcluidosDeMesesAnteriores: > 0 } rp ? $"{N(rp.ConcluidosDeMesesAnteriores)} de meses anteriores" : "inclui pedidos de meses anteriores", Verde),
            (N(d.PedidosEmAbertoFimMes), "Em aberto no fim do mês", d.ResumoPedidos != null ? $"{N(d.ResumoPedidos.EmAbertoInicio)} no início do mês" : "", Laranja),
            (d.TempoMedioMes != null ? Dias(d.TempoMedioMes.Value) : "—", "Tempo médio de conclusão",
                d.TempoMedioAno != null ? $"média do ano: {Dias(d.TempoMedioAno.Value)}" : "", TurquesaEscuro));

        if (d.ResumoPedidos is { } p)
        {
            RelatorioPedidos.RelatorioPedidosPdf.NotaConcluidos(col, p);
            RelatorioPedidos.RelatorioPedidosPdf.GraficoFluxo(col, p,
                "Figura 5 — Pedidos em aberto no início do mês, recebidos, concluídos e em aberto no fim do mês.");
        }

        col.Item().ShowEntire().Column(bloco =>
        {
            Subtitulo(bloco, $"Pedidos recebidos e concluídos em {d.Ano}");
            var meses = Enumerable.Range(0, d.Mes).ToList();
            bloco.Item().Height(140).Svg(size => GraficosSvg.ColunasDuplas(size.Width, size.Height,
                meses.Select(m => MesesCurto[m]).ToList(),
                meses.Select(m => d.PedidosRecebidosPorMes[m]).ToList(), "Recebidos", AzulMedio,
                meses.Select(m => d.PedidosConcluidosPorMes[m]).ToList(), "Concluídos", Verde));
            Legenda(bloco, "Figura 6 — Pedidos recebidos e concluídos em cada mês do ano.");
        });

        if (d.TemposConclusaoMes.Sum(t => t.Valor) > 0)
        {
            col.Item().ShowEntire().Row(row =>
            {
                row.RelativeItem(1.6f).Element(c => Painel(c, $"Tempo de conclusão dos pedidos concluídos em {NomeMesMin(d.Mes)}", p =>
                    p.Item().Height(GraficosSvg.AlturaBarrasHorizontais(d.TemposConclusaoMes.Count, 19)).Svg(size =>
                        GraficosSvg.BarrasHorizontais(size.Width, d.TemposConclusaoMes.Select(t => (t.Nome, t.Valor)).ToList(), Verde,
                            new[] { "#15803D", Verde, "#4ADE80", Laranja, Vermelho }, larguraRotulo: 80, alturaLinha: 19))));
                row.ConstantItem(10);
                var total = d.TemposConclusaoMes.Sum(t => t.Valor);
                var ate7 = d.TemposConclusaoMes.Take(3).Sum(t => t.Valor);
                row.RelativeItem().Element(c => Painel(c, "Concluídos até 7 dias", p =>
                {
                    p.Item().AlignCenter().Width(86).Height(86).Svg(size => GraficosSvg.AnelProgresso(size.Width, 100.0 * ate7 / total, Verde, "até 7 dias"));
                    p.Item().PaddingTop(3).AlignCenter().Text($"{N(ate7)} de {N(total)} pedidos").FontSize(7.5f).FontColor(TextoSuave);
                }));
            });
            Legenda(col, "Figura 7 — Tempo de conclusão dos pedidos concluídos no mês (sem o tempo em espera).");
        }
        Paragrafo(col, TextoPedidos(d));

        if (d.ResumoPedidos is { EmAberto.Count: > 0 } r)
        {
            col.Item().ShowEntire().Column(bloco =>
            {
                Subtitulo(bloco, $"Pedidos por resolver a {d.DataReferencia.ToString("d 'de' MMMM", Pt)}");
                RelatorioPedidos.RelatorioPedidosPdf.TabelaEmAberto(bloco, r.EmAberto.Take(3).ToList());
            });
            if (r.EmAberto.Count > 3)
                RelatorioPedidos.RelatorioPedidosPdf.TabelaEmAberto(col, r.EmAberto.Skip(3).ToList(), cabecalho: false, inicio: 3);
            Legenda(col, "Tabela 4 — Pedidos em aberto no fim do mês (de qualquer mês). Dias: desde a data do pedido " +
                         "(laranja acima de 7, vermelho acima de 21). A lista completa dos pedidos concluídos está no relatório do módulo de Pedidos.");
        }
    }

    private static string TextoPedidos(DadosRelatorioMensal d)
    {
        var frases = new List<string>();
        if (d.PedidosRecebidos == 0 && d.PedidosConcluidosNoMes == 0)
            return "Não foram recebidos nem concluídos pedidos de intervenção neste mês.";
        frases.Add($"Em {NomeMesMin(d.Mes)} foram recebidos {Plural(d.PedidosRecebidos, "pedido", "pedidos")} e concluídos " +
                   $"{Plural(d.PedidosConcluidosNoMes, "pedido", "pedidos")}.");
        if (d.PedidosConcluidosNoMes > d.PedidosRecebidos)
            frases.Add("Concluíram-se mais pedidos do que os que entraram, reduzindo os pedidos acumulados.");
        if (d.TempoMedioMes != null)
        {
            var t = $"Os pedidos feitos no mês e já concluídos demoraram, em média, {Dias(d.TempoMedioMes.Value)}";
            if (d.TempoMedioMesAnterior != null)
                t += d.TempoMedioMes < d.TempoMedioMesAnterior
                    ? $", menos do que em {NomeMesMin(MesAnteriorNum(d))} ({Dias(d.TempoMedioMesAnterior.Value)})"
                    : $", contra {Dias(d.TempoMedioMesAnterior.Value)} em {NomeMesMin(MesAnteriorNum(d))}";
            if (d.TempoMedioAno != null) t += $"; a média do ano é de {Dias(d.TempoMedioAno.Value)}";
            frases.Add(t + ".");
        }
        frases.Add(d.PedidosEmAbertoFimMes == 0
            ? "No fim do mês não havia pedidos por resolver."
            : $"No fim do mês {(d.PedidosEmAbertoFimMes == 1 ? "ficou 1 pedido" : $"ficaram {N(d.PedidosEmAbertoFimMes)} pedidos")} por resolver.");
        return string.Join(" ", frases);
    }

    // =========================================================================================
    // 04 — Equipamento
    // =========================================================================================

    private static void ComporEquipamento(ColumnDescriptor col, DadosRelatorioMensal d)
    {
        col.Item().Height(14);
        // Título, introdução e cartões no mesmo bloco: o título nunca fica sozinho no fundo da página.
        col.Item().ShowEntire().Column(bloco =>
        {
        AberturaCapitulo(bloco, SecEquipamento, Numero(d, SecEquipamento), "Equipamento",
            "Movimentos do equipamento informático das escolas: instalação de equipamento novo, recolhas para reparação, " +
            "devoluções às escolas e abates.");

        Kpis(bloco,
            (N(d.NovosEntregues), "Equipamentos novos instalados", d.EscolasComNovos > 0 ? $"em {Plural(d.EscolasComNovos, "escola", "escolas")}" : $"{N(d.NovosEntreguesAno)} no ano", Verde),
            (N(d.Recolhas), "Recolhidos para reparação", "levados das escolas para a DISIA", Laranja),
            (N(d.EntreguesNoMes), "Devolvidos às escolas", "reparados e entregues", Azul),
            (N(d.PendentesReparacao), "Pendentes no fim do mês", "a aguardar reparação ou entrega", d.PendentesReparacao > 0 ? Vermelho : TextoSuave));
        });

        if (d.NovosPorTipo.Count > 0)
            col.Item().ShowEntire().Column(bloco =>
            {
                Subtitulo(bloco, "Equipamento novo por tipo");
                bloco.Item().Height(GraficosSvg.AlturaBarrasHorizontais(d.NovosPorTipo.Count, 20)).Svg(size =>
                    GraficosSvg.BarrasHorizontais(size.Width, d.NovosPorTipo.Select(t => (t.Nome, t.Valor)).ToList(), Verde, larguraRotulo: 150));
                Legenda(bloco, "Figura 8 — Equipamento novo instalado no mês, por tipo.");
            });

        var frases = new List<string>();
        if (d.NovosEntregues > 0)
            frases.Add($"{Foram(d.NovosEntregues, "instalado", "instalados")} {Plural(d.NovosEntregues, "equipamento novo", "equipamentos novos")} " +
                       $"({N(d.NovosEntreguesAno)} desde o início do ano).");
        if (d.Recolhas > 0 || d.EntreguesNoMes > 0)
            frases.Add($"{Foram(d.Recolhas, "recolhido", "recolhidos")} {Plural(d.Recolhas, "equipamento", "equipamentos")} para reparação e " +
                       $"{(d.EntreguesNoMes == 1 ? "devolvido" : "devolvidos")} " +
                       $"{Plural(d.EntreguesNoMes, "equipamento", "equipamentos")} às escolas" +
                       (d.EntreguesNoMes >= d.Recolhas && d.Recolhas > 0 ? ", acompanhando o ritmo das recolhas." : "."));
        if (d.AbatesNoMes > 0) frases.Add($"{Foram(d.AbatesNoMes, "abatido", "abatidos")} {Plural(d.AbatesNoMes, "equipamento", "equipamentos")} sem condições de reparação.");
        frases.Add(d.PendentesReparacao == 0
            ? "No fim do mês não havia equipamento pendente de reparação ou entrega."
            : $"No fim do mês {(d.PendentesReparacao == 1 ? "estava 1 equipamento" : $"estavam {N(d.PendentesReparacao)} equipamentos")} a aguardar reparação ou entrega.");
        if (d.ParqueTotal > 0)
            frases.Add($"O inventário conta atualmente com {N(d.ParqueTotal)} equipamentos registados nas escolas.");
        Paragrafo(col, string.Join(" ", frases));
    }

    /// <summary>"Foi instalado" / "Foram instalados", conforme o número.</summary>
    private static string Foram(int n, string singular, string plural) => n == 1 ? $"Foi {singular}" : $"Foram {plural}";

    // =========================================================================================
    // 05 — SIGA
    // =========================================================================================

    private static void ComporSiga(ColumnDescriptor col, DadosRelatorioMensal d)
    {
        AberturaCapitulo(col, SecSiga, Numero(d, SecSiga), "Gestão da Plataforma SIGA",
            "Sou responsável pela gestão da plataforma SIGA (Sistema Integrado de Gestão e Aprendizagem), utilizada pelas " +
            "escolas do 1.º ciclo e jardins de infância do concelho. A plataforma articula os processos educativos entre o " +
            "Município, as Juntas de Freguesia, fornecedores, parceiros, IPSS, encarregados de educação, agrupamentos e " +
            "escolas. Asseguro o seu suporte técnico e funcional, contribuindo para o correto funcionamento dos serviços e " +
            "para a eficiência da comunicação entre todas as entidades envolvidas.");

        Kpis(col,
            (N(d.SigaTipificacao), "Alterações de tipificação", "tickets reencaminhados para o workflow correto", AzulMedio),
            (N(d.SigaEstado), "Correções de estado", "tickets reabertos ou corrigidos", Turquesa),
            (N(d.SigaPasswords), "Palavras-passe alteradas", "apoio direto a utilizadores", Laranja),
            (N(d.SigaUtilizadores), "Utilizadores criados", "novos acessos à plataforma", Roxo));

        Lista(col, new[]
        {
            $"Gestão dos tickets do processo educativo: correção de tickets no workflow errado e das tipificações dos pedidos " +
            $"({Plural(d.SigaTipificacao, "ticket", "tickets")}), com envio para as respetivas Juntas de Freguesia.",
            $"Correção do estado dos tickets ({Plural(d.SigaEstado, "ticket", "tickets")}) — por exemplo, de «Fechado» para " +
            "«Em progresso» —, geralmente em pedidos realizados pelos serviços de educação.",
            $"Alteração de palavras-passe ({N(d.SigaPasswords)})" +
            (d.SigaUtilizadores > 0 ? $" e criação de {Plural(d.SigaUtilizadores, "novo utilizador", "novos utilizadores")}." : ".")
        }, AzulMedio, "Atividades na plataforma SIGA EDUBOX");

        // Antes: captura de ecrã dos "Pedidos existentes na plataforma SIGA". Agora: resumo gerado a partir
        // do módulo de Pedidos (pedidos que chegaram pela plataforma e situação no fim do mês).
        if (d.ResumoPedidos is { } rp)
        {
            col.Item().ShowEntire().Column(bloco =>
            {
                Subtitulo(bloco, "Pedidos de intervenção na plataforma");
                bloco.Item().Row(row =>
                {
                    row.RelativeItem().Element(c => Painel(c, $"Recebidos pela plataforma em {NomeMesMin(d.Mes)}", p =>
                    {
                        var pct = rp.Recebidos == 0 ? 0 : 100.0 * rp.ComNumeroSiga / rp.Recebidos;
                        p.Item().AlignCenter().Width(82).Height(82).Svg(size => GraficosSvg.AnelProgresso(size.Width, pct, Turquesa, "com nº SIGA"));
                        p.Item().PaddingTop(3).AlignCenter().Text($"{N(rp.ComNumeroSiga)} de {N(rp.Recebidos)} pedidos").FontSize(7.5f).FontColor(TextoSuave);
                    }));
                    row.ConstantItem(10);
                    row.RelativeItem(1.25f).Element(c => Painel(c, "Estado atual dos pedidos do mês", p =>
                    {
                        if (rp.EstadoPedidosDoMes.Count == 0)
                            p.Item().Height(100).AlignCenter().AlignMiddle().Text("Sem pedidos neste mês.").FontSize(8).Italic().FontColor(TextoSuave);
                        else
                            p.Item().Height(100).Svg(size => GraficosSvg.Donut(size.Width, size.Height,
                                rp.EstadoPedidosDoMes.Select(x => (x.Nome, x.Valor, x.CorHex)).ToList(), N(rp.Recebidos), "pedidos"));
                    }));
                    row.ConstantItem(10);
                    row.RelativeItem(1.25f).Element(c => Painel(c, "Em aberto no fim do mês", p =>
                    {
                        if (rp.EmAbertoPorEstado.Count == 0)
                            p.Item().Height(100).AlignCenter().AlignMiddle().Text("Sem pedidos em aberto.").FontSize(8).Italic().FontColor(Verde);
                        else
                            p.Item().Height(100).Svg(size => GraficosSvg.Donut(size.Width, size.Height,
                                rp.EmAbertoPorEstado.Select(x => (x.Nome, x.Valor, x.CorHex)).ToList(), N(rp.EmAbertoFim), "em aberto"));
                    }));
                });
                Legenda(bloco, "Figura 9 — Pedidos de intervenção recebidos com número de suporte da plataforma SIGA, estado dos pedidos do mês e pedidos por resolver.");
            });
            Paragrafo(col,
                $"Em {NomeMesMin(d.Mes)}, {N(rp.ComNumeroSiga)} dos {Plural(rp.Recebidos, "pedido de intervenção recebido", "pedidos de intervenção recebidos")} " +
                $"chegaram através da plataforma SIGA ({Pct(rp.ComNumeroSiga, Math.Max(1, rp.Recebidos))}; no conjunto do ano, " +
                $"{Pct(rp.ComNumeroSigaAno, Math.Max(1, rp.RecebidosAno))}). No fim do mês " +
                (rp.EmAbertoFim == 0 ? "não havia pedidos por resolver." : $"{(rp.EmAbertoFim == 1 ? "ficou 1 pedido" : $"ficaram {N(rp.EmAbertoFim)} pedidos")} por resolver") +
                (rp.EmAbertoFim > 0 ? $" — ver o capítulo {Numero(d, SecPedidos):00}, onde o fluxo de pedidos do mês é analisado em detalhe." : ""));
        }

        if (d.SigaTotal > 0)
            col.Item().ShowEntire().Row(row =>
            {
                row.RelativeItem().Element(c => Painel(c, $"Operações em {NomeMesMin(d.Mes)}", p =>
                    p.Item().Height(118).Svg(size => GraficosSvg.Donut(size.Width, size.Height, new List<(string, int, string)>
                    {
                        ("Tipificação", d.SigaTipificacao, AzulMedio),
                        ("Estado de tickets", d.SigaEstado, Turquesa),
                        ("Palavras-passe", d.SigaPasswords, Laranja),
                        ("Utilizadores", d.SigaUtilizadores, Roxo)
                    }, N(d.SigaTotal), "operações"))));
                var meses = d.SigaPorMes.Where(m => m.Total > 0).ToList();
                if (meses.Count >= 2)
                {
                    row.ConstantItem(10);
                    row.RelativeItem().Element(c => Painel(c, $"Evolução em {d.Ano}", p =>
                        p.Item().Height(118).Svg(size => GraficosSvg.ColunasEmpilhadas(size.Width, size.Height,
                            meses.Select(m => MesesCurto[m.Mes - 1]).ToList(),
                            new List<(string, string, IReadOnlyList<int>)>
                            {
                                ("Tipif.", AzulMedio, meses.Select(m => m.Tipificacao).ToList()),
                                ("Estado", Turquesa, meses.Select(m => m.EstadoTickets).ToList()),
                                ("Passw.", Laranja, meses.Select(m => m.Passwords).ToList()),
                                ("Utiliz.", Roxo, meses.Select(m => m.Utilizadores).ToList())
                            }))));
                }
            });
        if (d.SigaTotal > 0)
            Legenda(col, "Figura 10 — Operações de gestão na plataforma SIGA no mês e ao longo do ano (meses com registo).");
        Paragrafo(col, TextoSiga(d));
    }

    private static string TextoSiga(DadosRelatorioMensal d)
    {
        var itens = new List<(string Descricao, int Valor)>
        {
            ("a alteração de tipificação de tickets", d.SigaTipificacao),
            ("a correção de estado de tickets", d.SigaEstado),
            ("a alteração de palavras-passe", d.SigaPasswords),
            ("a criação de utilizadores", d.SigaUtilizadores),
        };
        if (d.SigaTotal == 0) return $"Não foram registadas operações de gestão na plataforma SIGA em {MesAno(d)}.";
        var ordenados = itens.Where(i => i.Valor > 0).OrderByDescending(i => i.Valor).ToList();
        var texto = $"Em {MesAno(d)} {(d.SigaTotal == 1 ? "foi realizada 1 operação" : $"foram realizadas {N(d.SigaTotal)} operações")} de gestão na plataforma. ";
        texto += ordenados.Count == 1
            ? $"{(d.SigaTotal == 1 ? "Correspondeu" : "Todas corresponderam")} à {ordenados[0].Descricao.Substring(2)}. "
            : $"A mais frequente foi {ordenados[0].Descricao} ({N(ordenados[0].Valor)}, {Pct(ordenados[0].Valor, d.SigaTotal)} do total), " +
              $"seguida d{ordenados[1].Descricao} ({N(ordenados[1].Valor)}). ";
        texto += "As alterações de tipificação e as correções de estado dizem respeito a tickets do processo educativo que é " +
                 "necessário reencaminhar para o workflow correto — nomeadamente para as Juntas de Freguesia — ou reabrir; as " +
                 "alterações de palavras-passe e a criação de utilizadores correspondem ao apoio direto aos utilizadores.";
        if (d.SigaAno > d.SigaTotal)
            texto += $" Desde o início do ano registaram-se {N(d.SigaAno)} operações.";
        return texto;
    }

    // =========================================================================================
    // 06 — Atividades da DISIA
    // =========================================================================================

    private static void ComporDisia(ColumnDescriptor col, DadosRelatorioMensal d)
    {
        AberturaCapitulo(col, SecDisia, Numero(d, SecDisia), "Atividades da DISIA",
            $"Atividades realizadas em {MesAno(d)} fora do âmbito direto de uma intervenção numa escola — em instalações " +
            "municipais, juntas de freguesia e outros equipamentos do concelho —, agrupadas por categoria.");

        if (d.Atividades.Count == 0)
        {
            SemRegistos(col, "Não foram registadas atividades da DISIA neste mês.");
            return;
        }

        var locais = d.Atividades.Where(a => a.Local.Length > 0).Select(a => a.Local).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        var concluidas = d.Atividades.Where(a => a.Estado == "Concluída").Sum(a => a.Quantidade);
        Kpis(col,
            (N(d.DisiaServicos), "Atividades realizadas", DetalheVariacao(d.DisiaServicos, d.DisiaMesAnterior), Roxo),
            (N(d.DisiaPorCategoria.Count), "Categorias", d.DisiaPorCategoria.FirstOrDefault() is { } c ? $"principal: {c.Nome}" : "", AzulMedio),
            (N(locais), "Locais diferentes", "serviços e equipamentos municipais", TurquesaEscuro),
            (Pct(concluidas, d.DisiaServicos), "Concluídas", $"{N(concluidas)} de {N(d.DisiaServicos)}", Verde));

        col.Item().ShowEntire().Column(bloco =>
        {
            bloco.Item().Element(c => Painel(c, "Atividades por categoria", p =>
                p.Item().Height(Math.Max(110, 18 * d.DisiaPorCategoria.Count + 10)).Svg(size => GraficosSvg.Donut(size.Width, size.Height,
                    d.DisiaPorCategoria.Select(x => (x.Nome, x.Valor, x.CorHex)).ToList(), N(d.DisiaServicos), "atividades"))));
            Legenda(bloco, "Figura 11 — Atividades da DISIA por categoria (cores da aplicação).");
        });

        // Tabela agrupada por categoria
        var grupos = d.Atividades.GroupBy(a => a.Categoria).OrderByDescending(g => g.Sum(a => a.Quantidade)).ToList();
        foreach (var g in grupos)
        {
            var lista = g.OrderBy(a => a.Data).ToList();
            var cor = lista[0].Cor;
            col.Item().PaddingTop(6).ShowEntire().Column(bloco =>
            {
                bloco.Item().Background(cor).PaddingVertical(4).PaddingHorizontal(8).Row(r =>
                {
                    r.RelativeItem().Text(g.Key.ToUpper(Pt)).FontSize(8).Bold().FontColor(Colors.White).LetterSpacing(0.04f);
                    r.AutoItem().Text(Plural(lista.Sum(a => a.Quantidade), "atividade", "atividades")).FontSize(7.5f).Bold().FontColor(Colors.White);
                });
                TabelaAtividades(bloco, lista.Take(2).ToList(), 0, true);
            });
            if (lista.Count > 2) TabelaAtividades(col, lista.Skip(2).ToList(), 2, false);
        }
        col.Item().PaddingTop(6).Background(Navy).PaddingVertical(5).PaddingHorizontal(8).Row(r =>
        {
            r.RelativeItem().Text("TOTAL").FontSize(8.5f).Bold().FontColor(Colors.White);
            r.AutoItem().Text($"{Plural(d.Atividades.Count, "registo", "registos")}  ·  {Plural(d.DisiaServicos, "atividade", "atividades")}")
                .FontSize(8.5f).Bold().FontColor(Colors.White);
        });
        Legenda(col, "Tabela 5 — Atividades da DISIA no mês, por categoria.");
    }

    private static void TabelaAtividades(ColumnDescriptor col, IReadOnlyList<AtividadeMes> lista, int inicio, bool cabecalho)
    {
        col.Item().Table(t =>
        {
            t.ColumnsDefinition(c =>
            {
                c.ConstantColumn(40);
                c.RelativeColumn(2.1f);
                c.RelativeColumn(4.2f);
                c.ConstantColumn(28);
                c.ConstantColumn(58);
            });
            if (cabecalho)
                t.Header(h =>
                {
                    foreach (var cab in new[] { "Data", "Local", "Descrição", "Qtd.", "Estado" })
                        h.Cell().Element(c => c.Background(Fundo).BorderBottom(1).BorderColor(Contorno).PaddingVertical(3).PaddingHorizontal(5))
                            .Text(cab).FontSize(7).Bold().FontColor(Navy);
                });
            for (var i = 0; i < lista.Count; i++)
            {
                var a = lista[i];
                var n = inicio + i;
                IContainer Cel(IContainer c) => c.Background(n % 2 == 0 ? "#FFFFFF" : Fundo).BorderBottom(0.5f).BorderColor(Contorno)
                    .PaddingVertical(3).PaddingHorizontal(5);
                t.Cell().Element(Cel).Text(a.Data.ToString("dd/MM")).FontSize(7.3f).FontColor(TextoSuave);
                t.Cell().Element(Cel).Text(a.Local.Length > 0 ? a.Local : "—").FontSize(7.3f).FontColor(Navy);
                t.Cell().Element(Cel).Text(a.Descricao).FontSize(7.3f).LineHeight(1.2f);
                t.Cell().Element(Cel).AlignCenter().Text(N(a.Quantidade)).FontSize(7.3f).Bold();
                t.Cell().Element(Cel).Text(a.Estado).FontSize(7).FontColor(a.Estado == "Concluída" ? Verde : a.Estado == "Pendente" ? Vermelho : Laranja);
            }
        });
    }
}
