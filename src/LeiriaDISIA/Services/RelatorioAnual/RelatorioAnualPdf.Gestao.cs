using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace LeiriaDISIA.Services.RelatorioAnual;

public static partial class RelatorioAnualPdf
{
    // =========================================================================================
    // 06 — Pedidos de Intervenção
    // =========================================================================================

    private static void ComporPedidos(ColumnDescriptor col, RelatorioAnualDados d)
    {
        var p = d.Pedidos;
        AberturaCapitulo(col, SecPedidos, NumeroCapitulo(d, SecPedidos), "Pedidos de Intervenção",
            "Os pedidos de intervenção registam cada solicitação das escolas, desde o momento em que chega até à sua " +
            "conclusão. São a melhor medida da capacidade de resposta: quantos pedidos chegaram, quantos foram " +
            "resolvidos e em quanto tempo.");

        if (p.Recebidos == 0 && p.ConcluidosPorMes.Sum() == 0)
        {
            SemRegistos(col, $"Não há pedidos de intervenção registados em {d.Ano}.");
            return;
        }

        Kpis(col,
            (N(p.Recebidos), "Pedidos recebidos", $"{N(p.EmAberto)} ainda em aberto", Laranja),
            (Pct(p.Concluidos, p.Recebidos), "Taxa de conclusão", $"{N(p.Concluidos)} pedidos concluídos", Verde),
            (p.TempoMedianoDias != null ? N(p.TempoMedianoDias.Value, 1) : "—", "Dias — tempo mediano",
                p.TempoMedioDias != null ? $"média: {N(p.TempoMedioDias.Value, 1)} dias" : "", Azul),
            (p.PercentagemAte7Dias != null ? $"{N(p.PercentagemAte7Dias.Value)}%" : "—", "Resolvidos até 7 dias", "dos pedidos concluídos", TurquesaEscuro));

        col.Item().ShowEntire().Column(c =>
        {
            Subtitulo(c, "Pedidos recebidos e concluídos por mês");
            c.Item().Height(170).Svg(size => GraficosSvg.ColunasDuplas(size.Width, size.Height, MesesCurto,
                p.RecebidosPorMes, "Recebidos", Laranja, p.ConcluidosPorMes, "Concluídos", Verde));
            Legenda(c, "Figura 11 — Pedidos de intervenção recebidos (data do pedido) e concluídos (data de conclusão), por mês.");
        });

        var (mesMax, valorMax) = Maximo(p.RecebidosPorMes);
        var aPartirDoPico = p.RecebidosPorMes.Skip(mesMax).Sum();
        var texto = $"Ao longo do ano foram recebidos {N(p.Recebidos)} pedidos. {char.ToUpper(MesesNome[mesMax][0])}{MesesNome[mesMax][1..]} " +
                    $"foi o mês com mais pedidos ({N(valorMax)})";
        if (mesMax == 8) texto += ", coincidindo com o arranque do ano letivo";
        texto += ". ";
        if (mesMax > 0 && aPartirDoPico * 10 >= p.Recebidos * 7)
            texto += $"Desde {MesesNome[mesMax]} até ao final do período concentram-se {Pct(aPartirDoPico, p.Recebidos)} de todos os pedidos. ";
        texto += $"A resposta acompanhou a procura: {N(p.Concluidos)} pedidos ({Pct(p.Concluidos, p.Recebidos)}) estão já concluídos" +
                 (p.Cancelados > 0 ? $" e {N(p.Cancelados)} foram cancelados." : ".");
        Paragrafo(col, texto);

        if (p.DistribuicaoTempos.Count > 0)
        {
            col.Item().ShowEntire().Column(c =>
            {
                Subtitulo(c, "Tempo de conclusão");
                c.Item().Height(GraficosSvg.AlturaBarrasHorizontais(p.DistribuicaoTempos.Count, 21)).Svg(size => GraficosSvg.BarrasHorizontais(size.Width,
                    p.DistribuicaoTempos.Select(x => (x.Nome, x.Valor)).ToList(), Verde,
                    new[] { "#16A34A", "#22C55E", "#84CC16", "#F59E0B", "#F97316", "#DC2626" }, larguraRotulo: 110, alturaLinha: 21));
                Legenda(c, "Figura 12 — Pedidos concluídos no ano, por tempo até à conclusão (sem contar o tempo em espera de material).");
            });

            var rapidos = p.DistribuicaoTempos.Take(2).Sum(x => x.Valor);
            var totalConcluidos = p.DistribuicaoTempos.Sum(x => x.Valor);
            var leitura = $"Metade dos pedidos foi resolvida em {Dias(p.TempoMedianoDias ?? 0)} ou menos, e {Pct(rapidos, totalConcluidos)} " +
                          "ficaram concluídos até 3 dias após o pedido. ";
            if (p.TempoMedioDias != null && p.TempoMedianoDias != null && p.TempoMedioDias > p.TempoMedianoDias * 1.5)
                leitura += $"O tempo médio ({N(p.TempoMedioDias.Value, 1)} dias) é bastante superior à mediana porque é puxado para cima por " +
                           "um pequeno número de casos longos — frequentemente pedidos que dependem de terceiros (fornecedores, operadores " +
                           "de telecomunicações ou aquisição de material). A mediana é, por isso, o indicador que melhor descreve o " +
                           "tempo de resposta habitual.";
            Destaque(col, "Capacidade de resposta", leitura, Verde, "#ECFDF5");
        }

        if (p.EmAberto > 0)
        {
            var aviso = $"No momento da emissão deste relatório, {N(p.EmAberto)} pedidos recebidos em {d.Ano} continuam em aberto";
            aviso += p.EmAbertoHaMaisDe21Dias > 0
                ? $", {(p.EmAbertoHaMaisDe21Dias == p.EmAberto ? "todos" : $"{N(p.EmAbertoHaMaisDe21Dias)} dos quais")} há mais de 21 dias. Estes casos merecem acompanhamento prioritário, " +
                  "em especial os que aguardam material ou a intervenção de entidades externas."
                : ", todos com menos de 21 dias.";
            Paragrafo(col, aviso);
        }
    }

    // =========================================================================================
    // 07 — Equipamento
    // =========================================================================================

    private static void ComporEquipamento(ColumnDescriptor col, RelatorioAnualDados d)
    {
        var e = d.Equipamento;
        AberturaCapitulo(col, SecEquipamento, NumeroCapitulo(d, SecEquipamento), "Parque Informático e Equipamento",
            "O inventário do equipamento informático das escolas é a base para planear a manutenção e a renovação. " +
            "Este capítulo caracteriza o parque em uso, a sua idade e os sistemas operativos instalados, e resume o " +
            "equipamento novo entregue e as reparações efetuadas ao longo do ano.");

        if (d.InventarioEmCurso)
            Destaque(col, "Inventário em curso",
                "O parque informático das escolas ainda não está totalmente inventariado. O registo de cada equipamento " +
                "está a ser feito progressivamente, à medida que se realizam as intervenções nas escolas. Os números deste " +
                "capítulo refletem apenas o equipamento já registado e irão aumentar à medida que o inventário avança.",
                "#B45309", "#FFFBEB");

        Kpis(col,
            (N(e.TotalParque), "Equipamentos em uso", $"{N(e.PorTipo.Count)} tipos de equipamento", Azul),
            (N(e.Computadores), "Computadores", e.Computadores > 0 ? $"{Pct(e.Computadores, e.TotalParque)} do parque" : "", AzulMedio),
            (N(e.NovosEntregues), "Equipamentos novos entregues", e.EscolasComEquipamentoNovo > 1 ? $"em {N(e.EscolasComEquipamentoNovo)} escolas" : "instalados e registados", Verde),
            (N(e.Recolhas), "Recolhidos para reparação",
                e.TempoMedioReparacaoDias != null ? $"{N(e.TempoMedioReparacaoDias.Value, 1)} dias até à devolução" : "", Vermelho));

        if (e.TotalParque > 0)
        {
            col.Item().ShowEntire().Row(row =>
            {
                var tipos = e.PorTipo.Take(9).ToList();
                if (e.PorTipo.Count > 9) tipos.Add(new ItemValor("Outros", e.PorTipo.Skip(9).Sum(t => t.Valor)));
                row.RelativeItem(1.25f).Element(c => Painel(c, "Equipamento em uso, por tipo", p =>
                {
                    p.Item().Height(GraficosSvg.AlturaBarrasHorizontais(tipos.Count, 17)).Svg(size => GraficosSvg.BarrasHorizontais(size.Width,
                        tipos.Select(t => (t.Nome, t.Valor)).ToList(), AzulMedio, mostrarPercentagem: false, larguraRotulo: 112, alturaLinha: 17));
                }));
                row.ConstantItem(10);
                row.RelativeItem().Element(c => Painel(c, "Idade do parque (ano de aquisição)", p =>
                {
                    p.Item().Height(Math.Max(120, GraficosSvg.AlturaBarrasHorizontais(tipos.Count, 17) - 4)).Svg(size => GraficosSvg.Colunas(size.Width, size.Height,
                        e.IdadeFaixas.Select(f => f.Nome.Replace(" anos", "").Replace("Mais de ", "> ").Replace("Até ", "≤ ")).ToList(),
                        e.IdadeFaixas.Select(f => f.Valor).ToList(), TurquesaEscuro, Laranja, mostrarMedia: false));
                    p.Item().AlignCenter().Text("anos desde a aquisição").FontSize(6.5f).Italic().FontColor(TextoSuave);
                }));
            });
            Legenda(col, "Figura 13 — Composição e idade do parque informático em uso.");

            var comData = e.IdadeFaixas.Sum(f => f.Valor);
            var antigos = e.IdadeFaixas.Skip(3).Sum(f => f.Valor);
            var recentes = e.IdadeFaixas.First().Valor;
            var tipoPrincipal = e.PorTipo.First();
            var texto = $"O parque em uso é composto por {N(e.TotalParque)} equipamentos, sendo {tipoPrincipal.Nome.ToLower(Pt)} o tipo mais " +
                        $"numeroso ({N(tipoPrincipal.Valor)}). ";
            if (comData > 0)
                texto += $"Dos equipamentos com data de aquisição conhecida, {Pct(antigos, comData)} têm 9 ou mais anos — uma parte significativa " +
                         $"que se aproxima ou ultrapassa o fim da vida útil — e {Pct(recentes, comData)} foram adquiridos nos últimos 2 anos. ";
            if (e.SemDataAquisicao > 0)
                texto += $"{N(e.SemDataAquisicao)} equipamentos não têm data de aquisição registada.";
            Paragrafo(col, texto);
        }

        // Sistemas operativos + Windows 10
        if (e.Computadores > 0 && e.SistemasOperativos.Count > 0)
        {
            var coresSo = new Dictionary<string, string>
            {
                ["Windows 11"] = Verde, ["Windows 10"] = Laranja, ["Windows 7"] = Vermelho, ["Windows 8"] = Vermelho,
                ["Linux"] = Roxo, ["macOS"] = "#64748B", ["Não indicado"] = "#CBD5E1"
            };
            col.Item().ShowEntire().Column(c =>
            {
                Subtitulo(c, "Sistemas operativos dos computadores");
                c.Item().Height(120).Svg(size => GraficosSvg.Donut(size.Width, size.Height,
                    e.SistemasOperativos.Select(s => (s.Nome, s.Valor, coresSo.GetValueOrDefault(s.Nome, "#94A3B8"))).ToList(),
                    N(e.Computadores), "computadores"));
                Legenda(c, "Figura 14 — Computadores em uso por versão do sistema operativo.");
            });

            if (e.ComputadoresWindows10 > 0)
                Destaque(col, "Atenção — fim de suporte do Windows 10",
                    $"{N(e.ComputadoresWindows10)} computadores ({Pct(e.ComputadoresWindows10, e.Computadores)} dos computadores em uso) " +
                    "ainda utilizam o Windows 10, cujo suporte gratuito pela Microsoft terminou a 14 de outubro de 2025. Sem " +
                    "atualizações de segurança, estes equipamentos ficam mais expostos a vulnerabilidades. Recomenda-se planear a " +
                    "migração para o Windows 11 nos equipamentos compatíveis e a substituição dos restantes, dando prioridade aos " +
                    "computadores mais utilizados (secretarias e salas de aula).",
                    "#B45309", "#FFFBEB");
        }

        // Obsolescência
        var totalObs = e.ObsolescenciaAtual + e.ObsolescenciaAMonitorizar + e.ObsolescenciaObsoleto + e.ObsolescenciaSemDados;
        if (totalObs > 0)
        {
            col.Item().ShowEntire().Column(c =>
            {
                Subtitulo(c, "Estado de obsolescência");
                c.Item().Height(48).Svg(size => GraficosSvg.BarraSegmentada(size.Width, new List<(string, int, string)>
                {
                    ("Atual", e.ObsolescenciaAtual, Verde),
                    ("A monitorizar", e.ObsolescenciaAMonitorizar, Laranja),
                    ("Obsoleto", e.ObsolescenciaObsoleto, Vermelho),
                    ("Sem dados", e.ObsolescenciaSemDados, "#CBD5E1"),
                }));
                Legenda(c, "Figura 15 — Classificação de obsolescência do equipamento em uso (idade e especificações técnicas).");
            });
            var avaliados = totalObs - e.ObsolescenciaSemDados;
            if (avaliados > 0)
                Paragrafo(col,
                    $"Dos {N(avaliados)} equipamentos com informação suficiente para avaliação, {N(e.ObsolescenciaObsoleto)} " +
                    $"({Pct(e.ObsolescenciaObsoleto, avaliados)}) estão classificados como obsoletos e {N(e.ObsolescenciaAMonitorizar)} " +
                    $"({Pct(e.ObsolescenciaAMonitorizar, avaliados)}) devem ser monitorizados. Esta classificação, calculada automaticamente " +
                    "pela aplicação a partir da idade e das características de cada equipamento, é uma base objetiva para priorizar " +
                    "substituições em futuros processos de aquisição.");
        }

        // Novo equipamento e reparações
        if (e.NovosEntregues > 0 || e.Recolhas > 0)
        {
            col.Item().ShowEntire().Column(bloco =>
            {
                Subtitulo(bloco, "Equipamento novo e reparações");
                bloco.Item().Row(row =>
                {
                    if (e.NovosEntregues > 0)
                    {
                        row.RelativeItem().Element(c => Painel(c, $"Equipamento novo entregue ({N(e.NovosEntregues)})", p =>
                        {
                            p.Item().Height(GraficosSvg.AlturaBarrasHorizontais(e.NovosPorTipo.Count, 17)).Svg(size => GraficosSvg.BarrasHorizontais(size.Width,
                                e.NovosPorTipo.Select(t => (t.Nome, t.Valor)).ToList(), Verde, mostrarPercentagem: false, larguraRotulo: 112, alturaLinha: 17));
                        }));
                    }
                    if (e.NovosEntregues > 0 && e.Recolhas > 0) row.ConstantItem(10);
                    if (e.Recolhas > 0)
                    {
                        row.RelativeItem().Element(c => Painel(c, $"Equipamento recolhido para reparação ({N(e.Recolhas)})", p =>
                        {
                            p.Item().Height(110).Svg(size => GraficosSvg.Donut(size.Width, size.Height, new List<(string, int, string)>
                            {
                                ("Devolvido à escola", e.RecolhasEntregues, Verde),
                                ("Por entregar", e.RecolhasPendentes, Laranja),
                                ("Abatido (sem reparação)", e.RecolhasAbatidas, "#64748B"),
                            }, N(e.Recolhas), "recolhas"));
                        }));
                    }
                });
            });
            Legenda(col, "Figura 16 — Equipamento novo entregue às escolas, por tipo, e situação dos equipamentos recolhidos para reparação.");

            var partes = new List<string>();
            if (e.NovosEntregues > 0)
                partes.Add($"Foram entregues {Plural(e.NovosEntregues, "equipamento novo", "equipamentos novos")}" +
                           (e.EscolasComEquipamentoNovo > 1 ? $" em {N(e.EscolasComEquipamentoNovo)} escolas" : "") +
                           $", com destaque para {ListaNatural(e.NovosPorTipo.Take(2).Select(t => $"{t.Nome.ToLower(Pt)} ({N(t.Valor)})").ToList())}.");
            if (e.Recolhas > 0)
            {
                var r = $"Foram recolhidos {N(e.Recolhas)} equipamentos para reparação nas instalações da DISIA: {N(e.RecolhasEntregues)} " +
                        (e.RecolhasEntregues == 1 ? "já foi devolvido à escola" : "já foram devolvidos às escolas");
                if (e.TempoMedioReparacaoDias != null) r += $", em média {N(e.TempoMedioReparacaoDias.Value, 1)} dias após a recolha";
                if (e.RecolhasPendentes > 0)
                    r += e.RecolhasPendentes == 1 ? "; 1 continua em reparação ou a aguardar entrega" : $"; {N(e.RecolhasPendentes)} continuam em reparação ou a aguardar entrega";
                if (e.RecolhasAbatidas > 0)
                    r += e.RecolhasAbatidas == 1 ? "; 1 não tinha reparação e foi abatido" : $"; {N(e.RecolhasAbatidas)} não tinham reparação e foram abatidos";
                partes.Add(r + ".");
            }
            if (e.Abates > 0) partes.Add(e.Abates == 1 ? "No total, foi registado 1 abate de equipamento no ano."
                : $"No total, foram registados {N(e.Abates)} abates de equipamento no ano.");
            Paragrafo(col, string.Join(" ", partes) +
                " A reparação interna evita custos de substituição e prolonga a vida útil do equipamento.");
        }
    }

    // =========================================================================================
    // 08 — Atividades DISIA
    // =========================================================================================

    private static void ComporAtividadesDisia(ColumnDescriptor col, RelatorioAnualDados d)
    {
        var a = d.AtividadesDisia;
        AberturaCapitulo(col, SecDisia, NumeroCapitulo(d, SecDisia), "Atividades da DISIA",
            "Para além das intervenções nas escolas, a DISIA assegura um conjunto alargado de tarefas de suporte: " +
            "redes e comunicações, preparação e formatação de equipamento, apoio a utilizadores, videovigilância, " +
            "pareceres técnicos, documentação e desenvolvimento de aplicações, entre outras.");

        if (a.Total == 0)
        {
            SemRegistos(col, $"Não há atividades da DISIA registadas em {d.Ano}.");
            return;
        }

        var mesesComAtividade = a.PorMes.Count(v => v > 0);
        Kpis(col,
            (N(a.Total), "Atividades realizadas", $"{N(a.Registos)} registos", Roxo),
            (N(a.PorCategoria.Count), "Áreas de atividade", a.PorCategoria.Count > 0 ? $"principal: {a.PorCategoria[0].Nome}" : "", AzulMedio),
            (Pct(a.Concluidas, a.Total), "Concluídas", $"{N(a.Concluidas)} de {N(a.Total)}", Verde),
            (mesesComAtividade > 0 ? N((double)a.Total / mesesComAtividade, 1) : "—", "Média por mês com atividade", $"{N(mesesComAtividade)} meses com registos", TurquesaEscuro));

        col.Item().ShowEntire().Column(c =>
        {
            Subtitulo(c, "Atividades por área");
            c.Item().Height(GraficosSvg.AlturaBarrasHorizontais(a.PorCategoria.Count, 19)).Svg(size => GraficosSvg.BarrasHorizontais(size.Width,
                a.PorCategoria.Select(x => (x.Nome, x.Valor)).ToList(), Roxo, a.PorCategoria.Select(x => x.CorHex).ToList(),
                larguraRotulo: 170, alturaLinha: 19));
            Legenda(c, "Figura 17 — Atividades da DISIA por área de atividade.");
        });

        var top3 = a.PorCategoria.Take(3).ToList();
        Paragrafo(col,
            $"Foram realizadas {N(a.Total)} atividades em {N(a.PorCategoria.Count)} áreas distintas. As três áreas com mais atividade — " +
            $"{ListaNatural(top3.Select(x => $"{x.Nome} ({N(x.Valor)})").ToList())} — representam {Pct(top3.Sum(x => x.Valor), a.Total)} do total " +
            "e mostram onde se concentrou o trabalho de bastidores que sustenta o funcionamento das escolas e dos serviços.");

        col.Item().ShowEntire().Column(c =>
        {
            Subtitulo(c, "Distribuição ao longo do ano");
            c.Item().Height(150).Svg(size => GraficosSvg.Colunas(size.Width, size.Height, MesesCurto, a.PorMes, Roxo, Turquesa,
                mostrarMedia: false));
            Legenda(c, "Figura 18 — Atividades da DISIA por mês.");
        });
        var (mesMax, valorMax) = Maximo(a.PorMes);
        var ferias = a.PorMes[6] + a.PorMes[7];
        Paragrafo(col,
            $"O mês com mais atividades foi {MesesNome[mesMax]} ({N(valorMax)}). " +
            (ferias * 5 >= a.Total
                ? $"Os meses de julho e agosto somaram {N(ferias)} atividades ({Pct(ferias, a.Total)}), mostrando como o período sem aulas é " +
                  "aproveitado para trabalho que não pode ser feito com as escolas em funcionamento — manutenção de redes, preparação de " +
                  "equipamento e projetos internos."
                : ""));
    }

    // =========================================================================================
    // 09 — SIGA
    // =========================================================================================

    private static void ComporSiga(ColumnDescriptor col, RelatorioAnualDados d)
    {
        var s = d.Siga;
        AberturaCapitulo(col, SecSiga, NumeroCapitulo(d, SecSiga), "Gestão da Plataforma SIGA",
            "A plataforma SIGA (Sistema Integrado de Gestão e Aprendizagem) é utilizada pelas escolas do 1.º Ciclo e " +
            "jardins de infância do concelho e liga o Município, as Juntas de Freguesia, os agrupamentos, as escolas, " +
            "os fornecedores e as famílias. A DISIA assegura o seu suporte técnico e funcional.");

        if (s.Meses.Count == 0)
        {
            SemRegistos(col, $"Não foram registados dados mensais da plataforma SIGA em {d.Ano}.");
            return;
        }

        Kpis(col,
            (N(s.TotalOperacoes), "Operações de gestão", $"{N(s.Meses.Count)} meses com registo", Azul),
            (N(s.TotalTipificacao), "Alterações de tipificação", "tickets reencaminhados", TurquesaEscuro),
            (N(s.TotalEstadoTickets), "Correções de estado", "tickets reabertos ou corrigidos", Laranja),
            (N(s.TotalPasswords + s.TotalUtilizadores), "Apoio a utilizadores", $"{N(s.TotalPasswords)} palavras-passe · {N(s.TotalUtilizadores)} novos", Roxo));

        var rotulos = s.Meses.Select(m => MesesCurto[m.Mes - 1]).ToList();
        col.Item().ShowEntire().Column(c =>
        {
            Subtitulo(c, "Operações por mês");
            c.Item().Height(175).Svg(size => GraficosSvg.ColunasEmpilhadas(size.Width, size.Height, rotulos, new List<(string, string, IReadOnlyList<int>)>
            {
                ("Alteração de tipificação", TurquesaEscuro, s.Meses.Select(m => m.Tipificacao).ToList()),
                ("Correção de estado", Laranja, s.Meses.Select(m => m.EstadoTickets).ToList()),
                ("Palavras-passe", Roxo, s.Meses.Select(m => m.Passwords).ToList()),
                ("Novos utilizadores", AzulMedio, s.Meses.Select(m => m.Utilizadores).ToList()),
            }));
            Legenda(c, $"Figura {(d.ApenasEscolas ? 17 : 19)} — Operações de gestão na plataforma SIGA, por mês e tipo.");
        });

        var tipos = new List<(string Nome, int Valor)>
        {
            ("as alterações de tipificação", s.TotalTipificacao), ("as correções de estado de tickets", s.TotalEstadoTickets),
            ("as alterações de palavras-passe", s.TotalPasswords), ("a criação de utilizadores", s.TotalUtilizadores)
        }.OrderByDescending(t => t.Valor).ToList();
        Paragrafo(col,
            $"Nos {N(s.Meses.Count)} meses com registo ({ListaNatural(s.Meses.Select(m => MesesNome[m.Mes - 1]).ToList())}) foram realizadas " +
            $"{N(s.TotalOperacoes)} operações de gestão na plataforma. Predominaram {tipos[0].Nome} ({N(tipos[0].Valor)}, " +
            $"{Pct(tipos[0].Valor, s.TotalOperacoes)}). As alterações de tipificação e as correções de estado garantem que cada pedido do " +
            "processo educativo segue o percurso certo — nomeadamente até às Juntas de Freguesia —, enquanto as alterações de " +
            "palavras-passe e a criação de utilizadores asseguram o acesso de todos os intervenientes à plataforma.");

        if (s.Meses.Count < Math.Min(12, MesesConsiderados(d)))
            Destaque(col, "Nota",
                $"Os dados da plataforma SIGA são registados mensalmente no formulário do relatório mensal; em {d.Ano} existem registos " +
                $"para {N(s.Meses.Count)} meses. Os totais refletem apenas esses meses.", TextoSuave, Fundo);
    }

    // =========================================================================================
    // 10 — Logística
    // =========================================================================================

    private static void ComporLogistica(ColumnDescriptor col, RelatorioAnualDados d)
    {
        var l = d.Logistica;
        AberturaCapitulo(col, SecLogistica, NumeroCapitulo(d, SecLogistica), "Logística e Território",
            "O apoio às escolas implica deslocações constantes por todo o concelho, cuja rede escolar se estende por " +
            "zonas urbanas e rurais. Este capítulo dá uma ideia da dimensão do trabalho no terreno.");

        if (l.Deslocacoes == 0)
        {
            SemRegistos(col, "Sem deslocações registadas neste ano.");
            return;
        }

        Kpis(col,
            (N(l.Deslocacoes), "Deslocações às escolas", "escola + dia distintos", Navy),
            (N(l.DiasComIntervencoes), "Dias no terreno", $"{N((double)l.Deslocacoes / Math.Max(1, l.DiasComIntervencoes), 1)} escolas por dia, em média", AzulMedio),
            (N(l.KmEstimados), "Km percorridos (estimativa)", "ida e volta à sede", TurquesaEscuro),
            (l.DistanciaMediaKm != null ? N(l.DistanciaMediaKm.Value, 1) : "—", "Km — distância média", "de cada escola à sede", Laranja));

        var texto = $"Em {d.Ano} foram efetuadas {N(l.Deslocacoes)} deslocações a escolas, distribuídas por {N(l.DiasComIntervencoes)} dias de " +
                    $"trabalho no terreno. ";
        if (l.KmEstimados > 0)
            texto += $"Considerando a distância de cada escola à sede da DISIA, estima-se que tenham sido percorridos cerca de {N(l.KmEstimados)} km " +
                     $"(ida e volta, para as {N(l.DeslocacoesComDistancia)} deslocações com distância calculada). ";
        if (l.EscolaMaisDistante != null && l.EscolaMaisDistanteKm != null)
            texto += $"A escola mais distante é a {l.EscolaMaisDistante}, a {N(l.EscolaMaisDistanteKm.Value, 1)} km da sede.";
        Paragrafo(col, texto);

        Destaque(col, "Como foi calculada a estimativa",
            "Cada deslocação corresponde a uma escola visitada num dado dia. A estimativa de quilómetros soma, para cada " +
            "deslocação, a ida e volta entre a sede e a escola. Na prática, várias escolas são visitadas no mesmo percurso, " +
            "pelo que a distância real tende a ser inferior — o planeamento de rotas da aplicação permite precisamente " +
            "encadear visitas e reduzir quilómetros e tempo de viagem.", TextoSuave, Fundo);
    }

    // =========================================================================================
    // 11 — Conclusões
    // =========================================================================================

    private static void ComporConclusoes(ColumnDescriptor col, RelatorioAnualDados d)
    {
        var di = d.Intervencoes;
        var e = d.Equipamento;
        var p = d.Pedidos;
        AberturaCapitulo(col, SecConclusoes, NumeroCapitulo(d, SecConclusoes), "Conclusões e Perspetivas",
            $"Um balanço do ano de {d.Ano}, os principais desafios identificados e as propostas que decorrem da análise " +
            "dos dados apresentados neste relatório.");

        var cobertura = d.Escolas.TotalAtivas > 0 ? 100.0 * d.Escolas.Intervencionadas / d.Escolas.TotalAtivas : 0;
        SubtituloComParagrafo(col, "Balanço do ano",
            $"O ano de {d.Ano} fica marcado por um apoio próximo e contínuo à rede escolar do concelho: {N(di.Total)} intervenções em " +
            $"{N(d.Escolas.Intervencionadas)} estabelecimentos ({N(cobertura)}% da rede), " +
            (p.Recebidos > 0 ? $"{N(p.Recebidos)} pedidos acompanhados com {Pct(p.Concluidos, p.Recebidos)} já concluídos, " : "") +
            (d.ApenasEscolas ? "e " : $"{N(d.AtividadesDisia.Total)} atividades de suporte e ") + "a gestão diária da plataforma SIGA. " +
            (di.TotalAnoAnterior == null
                ? "A concentração de toda a informação na aplicação DSM permitiu, pela primeira vez, medir com rigor o volume, a "
                : "A concentração de toda a informação na aplicação DSM permite medir com rigor o volume, a ") +
            "distribuição e os tempos de resposta deste trabalho — e fundamentar as decisões em dados.");


        var fortes = new List<string>();
        if (di.Total > 0 && di.Fechadas * 100 >= di.Total * 95)
            fortes.Add($"Elevada taxa de resolução: {Pct(di.Fechadas, di.Total)} das intervenções ficaram fechadas.");
        if (p.TempoMedianoDias != null)
            fortes.Add($"Resposta rápida aos pedidos: tempo mediano de {Dias(p.TempoMedianoDias.Value)} e " +
                       $"{N(p.PercentagemAte7Dias ?? 0)}% dos pedidos resolvidos até 7 dias.");
        if (cobertura >= 50)
            fortes.Add($"Cobertura alargada da rede escolar, com {N(cobertura)}% dos estabelecimentos apoiados ao longo do ano.");
        if (e.TempoMedioReparacaoDias != null)
            fortes.Add($"Reparação interna de equipamento, com devolução às escolas em {N(e.TempoMedioReparacaoDias.Value, 1)} dias, em média.");
        if (di.ComPedidoOrigem > 0)
            fortes.Add("Rastreabilidade completa entre pedidos, intervenções, equipamento e plataforma SIGA.");
        fortes.Add(d.InventarioEmCurso
            ? "Inventário do parque informático centralizado e em construção a cada intervenção, com classificação automática de obsolescência."
            : "Inventário do parque informático atualizado e centralizado, com classificação automática de obsolescência.");
        Lista(col, fortes, Verde, "Pontos fortes");


        var desafios = new List<string>();
        if (e.ComputadoresWindows10 > 0)
            desafios.Add($"{N(e.ComputadoresWindows10)} computadores com Windows 10, já sem suporte gratuito da Microsoft — risco de segurança a mitigar.");
        var comData = e.IdadeFaixas.Sum(f => f.Valor);
        var antigos = e.IdadeFaixas.Skip(3).Sum(f => f.Valor);
        if (comData > 0 && antigos * 4 >= comData)
            desafios.Add($"Envelhecimento do parque: {Pct(antigos, comData)} do equipamento com data conhecida tem 9 ou mais anos.");
        if (e.ObsolescenciaObsoleto > 0)
            desafios.Add($"{N(e.ObsolescenciaObsoleto)} equipamentos classificados como obsoletos, a considerar em próximas aquisições.");
        if (p.EmAbertoHaMaisDe21Dias > 0)
            desafios.Add($"{N(p.EmAbertoHaMaisDe21Dias)} pedidos em aberto há mais de 21 dias, muitas vezes dependentes de material ou de entidades externas.");
        var recorrentes = d.Escolas.DistribuicaoPorEscola.Skip(3).Sum(x => x.Valor);
        if (recorrentes > 0)
            desafios.Add($"{N(recorrentes)} escolas com 6 ou mais intervenções no ano, a exigir uma abordagem preventiva.");
        if (di.Total > 0)
        {
            var (mesMax, valorMax) = Maximo(di.PorMes);
            var media = di.PorMes.Take(MesesConsiderados(d)).Average();
            if (media > 0 && valorMax > media * 1.8)
                desafios.Add($"Forte sazonalidade: {MesesNome[mesMax]} concentrou {N(valorMax / media, 1)} vezes a média mensal de intervenções.");
        }
        if (desafios.Count == 0) desafios.Add("Manter os níveis de resposta alcançados num contexto de crescimento do parque informático.");
        Lista(col, desafios, Laranja, "Desafios");


        var propostas = new List<string>();
        if (e.ComputadoresWindows10 > 0)
            propostas.Add("Plano de migração para Windows 11 (equipamentos compatíveis) e de substituição dos restantes, por fases e por agrupamento.");
        if (e.ObsolescenciaObsoleto > 0 || antigos > 0)
            propostas.Add("Programa plurianual de renovação do parque, priorizado pela classificação de obsolescência da aplicação.");
        if (recorrentes > 0)
            propostas.Add("Visitas de manutenção preventiva às escolas com mais ocorrências, antes do arranque do ano letivo.");
        if (d.InventarioEmCurso)
            propostas.Add("Concluir o inventário do parque informático de todas as escolas, para uma caracterização completa e um planeamento de renovação rigoroso.");
        propostas.Add("Antecipar para julho e agosto a preparação de equipamento e salas, aliviando o pico de setembro.");
        if (d.Siga.Meses.Count < Math.Min(12, MesesConsiderados(d)))
            propostas.Add("Registo mensal sistemático dos indicadores da plataforma SIGA, para uma série anual completa.");
        propostas.Add("Utilização regular do planeamento de rotas para agrupar visitas e reduzir deslocações.");
        Lista(col, propostas, AzulMedio, $"Propostas para {d.Ano + 1}");

        Destaque(col, "Nota final",
            "Os resultados apresentados refletem o empenho diário em garantir que as escolas do concelho dispõem de meios " +
            "informáticos funcionais e seguros, condição essencial para o ensino e para a gestão escolar. A continuidade do " +
            "registo rigoroso de toda a atividade na aplicação DSM permitirá, nos próximos anos, comparar resultados, medir a " +
            "evolução e apoiar com dados as decisões de investimento.", Azul, FundoAzul);
    }

    // =========================================================================================
    // Notas metodológicas
    // =========================================================================================

    private static void ComporNotas(ColumnDescriptor col, RelatorioAnualDados d)
    {
        col.Item().Section(SecNotas).PaddingTop(14).Text("Notas metodológicas").FontSize(10).Bold().FontColor(Navy);
        col.Item().PaddingTop(4).PaddingBottom(4).Height(0.8f).Background(Contorno);
        var notas = new[]
        {
            $"Fonte: aplicação DSM (DISIA School Manager), dados extraídos a {d.DataGeracao.ToString("d 'de' MMMM 'de' yyyy, 'às' HH:mm", Pt)}.",
            "Intervenções: contam-se as intervenções não canceladas, pelo mês e ano da intervenção. Uma intervenção pode envolver várias áreas técnicas.",
            "Pedidos: tempo de conclusão medido entre a data do pedido e a data de conclusão, sem contar o tempo em que o pedido esteve \"Em Espera\".",
            "Equipamento: o parque em uso exclui o equipamento abatido; a idade é calculada pelo ano de aquisição registado.",
            "Deslocações: cada combinação escola + dia conta como uma deslocação; os quilómetros são uma estimativa (ida e volta à sede).",
            d.AnoAnterior != null
                ? $"Comparação com {d.Ano - 1}: valores recalculados a partir dos registos da aplicação, com as mesmas regras; sem comparação dos indicadores do parque (estado atual)."
                : $"Comparação anual: o capítulo de comparação aparece automaticamente a partir do ano em que existam registos do ano anterior.",
            d.UltimoMesComDados is > 0 and < 12
                ? $"Ano em curso: as médias mensais consideram os meses de janeiro a {MesesNome[d.UltimoMesComDados - 1]}."
                : "As médias mensais consideram os 12 meses do ano."
        };
        foreach (var nota in notas)
            col.Item().PaddingBottom(2).Text(nota).FontSize(7.3f).FontColor(TextoSuave).LineHeight(1.3f);
    }
}
