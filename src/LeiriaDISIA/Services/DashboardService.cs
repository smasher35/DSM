using LeiriaDISIA.Data;
using LeiriaDISIA.Models;
using Microsoft.EntityFrameworkCore;

namespace LeiriaDISIA.Services;

public class DashboardResumo
{
    public int TotalAgrupamentos { get; set; }
    public int TotalEscolas { get; set; }
    public int TotalEdificios { get; set; }
    public int TotalJiIntegrados { get; set; }
    public int TotalJiIsolados { get; set; }
    public int TotalIntervencoesAnoCorrente { get; set; }
    public int TotalIntervencoesMesCorrente { get; set; }
    public int TotalIntervencoesGlobal { get; set; }

    /// <summary>Diagnóstico para quando TotalIntervencoesGlobal não bate certo com
    /// TotalIntervencoesAnoCorrente (ex.: 163 vs 162) — lista cada intervenção válida (não
    /// cancelada) cuja Data.Year não é o ano corrente, com Id/Data/Escola, para se conseguir
    /// identificar exatamente qual (ou quais) é a diferença sem precisar de abrir a base de dados
    /// diretamente. Mostrado como tooltip no cartão "Intervenções (total histórico)" do Dashboard
    /// quando não está vazia — ver DashboardView.xaml.cs.</summary>
    public List<string> IntervencoesForaDoAnoCorrente { get; set; } = new();
    public int PedidosPendentes { get; set; }

    /// <summary>Total de pedidos de intervenção "não concluídos", ou seja, a soma dos pedidos
    /// nos estados Pendente + Em Espera + Em Andamento (exclui Concluído e Cancelado). Usado no
    /// card "Pedidos não concluídos" do Dashboard.</summary>
    public int PedidosNaoConcluidos { get; set; }

    /// <summary>Total de equipamento informático do tipo "computador" (secretária, portátil, servidor).</summary>
    public int TotalComputadores { get; set; }
    /// <summary>Total de computadores atualmente recolhidos (fora da escola, ainda não entregues).</summary>
    public int TotalComputadoresRecolhidos { get; set; }

    /// <summary>Total de TODOS os equipamentos informáticos registados (qualquer tipo/estado).
    /// Usado como denominador (100%) nos gauges "Distribuição do Parque de Equipamento".</summary>
    public int TotalEquipamentoGeral { get; set; }
    /// <summary>Total de equipamentos do tipo "Computador de Secretária" (ver <see cref="Data.DbInitializer"/>).</summary>
    public int TotalComputadoresSecretaria { get; set; }
    /// <summary>Total de equipamentos do tipo "Portátil".</summary>
    public int TotalPortateis { get; set; }
    /// <summary>Total de equipamentos do tipo "Switch".</summary>
    public int TotalSwitches { get; set; }
    /// <summary>Total de equipamentos do tipo "Access Point".</summary>
    public int TotalAccessPoints { get; set; }
    /// <summary>Total de equipamentos do tipo "Impressora".</summary>
    public int TotalImpressoras { get; set; }
    /// <summary>Total de equipamento classificado como "Obsoleto" pelo índice de obsolescência
    /// (ver Administração → Obsolescência para ajustar os pesos e limiares do cálculo).</summary>
    public int TotalEquipamentoObsoleto { get; set; }

    /// <summary>Pendentes do lado da Escola: pedidos de intervenção feitos pelas escolas que
    /// ainda aguardam ação da DISIA.</summary>
    public int PendentesEscola { get; set; }
    /// <summary>Pendentes do lado da DISIA: equipamento já recolhido para as instalações da
    /// DISIA que ainda não foi entregue de volta (pendente de reparação/entrega).</summary>
    public int PendentesDisia { get; set; }

    /// <summary>Atividades da DISIA (fora do âmbito escolar) que ainda estão com o estado "Pendente".</summary>
    public int PendentesAtividadesDisia { get; set; }

    /// <summary>Total de atividades da DISIA já iniciadas mas ainda não concluídas, ou seja, a soma
    /// das atividades nos estados Pendente + Em Progresso + Em Espera (exclui Fechada e Cancelada).
    /// Usado no card "Atividades iniciadas mas não concluídas" do Dashboard.</summary>
    public int AtividadesDisiaNaoConcluidas { get; set; }

    public string? AgrupamentoMaisIntervencionado { get; set; }
    public int AgrupamentoMaisIntervencionadoTotal { get; set; }

    public string? EscolaMaisIntervencionada { get; set; }
    public int EscolaMaisIntervencionadaTotal { get; set; }

    public List<(string Mes, int Total)> IntervencoesPorMesAnoCorrente { get; set; } = new();
    public List<(string Categoria, int Total, string Cor)> IntervencoesPorCategoria { get; set; } = new();

    /// <summary>(2.3) Igual a <see cref="IntervencoesPorCategoria"/> mas restrito ao mês corrente,
    /// usado no gráfico "Intervenções por categoria (total) - Mês Corrente".</summary>
    public List<(string Categoria, int Total, string Cor)> IntervencoesPorCategoriaMesCorrente { get; set; } = new();

    /// <summary>Total de computadores (secretária, portátil, servidor) atualmente com o estado
    /// "Aguarda Entrega" — já reparados/prontos mas ainda por entregar à escola. (2.1)</summary>
    public int TotalComputadoresAguardamEntrega { get; set; }

    /// <summary>Abreviatura usada como rótulo/série no gráfico de barras (ver <see cref="Models.Agrupamento.Abreviatura"/>);
    /// Agrupamento guarda o nome completo, usado na legenda apresentada por baixo do gráfico.</summary>
    public List<(string Agrupamento, string Abreviatura, int Total)> IntervencoesPorAgrupamentoMesCorrente { get; set; } = new();
    public List<(string Agrupamento, string Abreviatura, int Total)> IntervencoesPorAgrupamentoAnoCorrente { get; set; } = new();

    /// <summary>(2.5) Intervenções por categoria, agrupadas por Agrupamento — total anual. Cada item
    /// da lista é uma categoria (com a sua cor) e os totais alinhados, posição a posição, com
    /// <see cref="AgrupamentosAbreviaturasAno"/>, para desenhar um gráfico de barras empilhadas.</summary>
    public List<string> AgrupamentosAbreviaturasAno { get; set; } = new();
    public string LegendaAgrupamentosAno { get; set; } = string.Empty;
    public List<(string Categoria, string Cor, List<int> Totais)> IntervencoesPorCategoriaEAgrupamentoAno { get; set; } = new();

    /// <summary>(2.5) Igual ao anterior, mas para o mês corrente.</summary>
    public List<string> AgrupamentosAbreviaturasMes { get; set; } = new();
    public string LegendaAgrupamentosMes { get; set; } = string.Empty;
    public List<(string Categoria, string Cor, List<int> Totais)> IntervencoesPorCategoriaEAgrupamentoMes { get; set; } = new();
}

public class DashboardService
{
    private readonly AppDbContext _db;
    public DashboardService(AppDbContext db) => _db = db;

    private static readonly string[] NomesMeses =
    {
        "Jan", "Fev", "Mar", "Abr", "Mai", "Jun", "Jul", "Ago", "Set", "Out", "Nov", "Dez"
    };

    private static bool IsJardimInfancia(string? tipo) =>
        tipo != null && tipo.Contains("Jardim", StringComparison.OrdinalIgnoreCase);

    private static bool IsComputador(string? tipo) =>
        tipo != null && (
            tipo.Contains("Computador", StringComparison.OrdinalIgnoreCase) ||
            tipo.Contains("Portátil", StringComparison.OrdinalIgnoreCase) ||
            tipo.Contains("Servidor", StringComparison.OrdinalIgnoreCase));

    /// <summary>Palavras que não entram na abreviatura automática (ver <see cref="GerarAbreviaturaAutomatica"/>).</summary>
    private static readonly HashSet<string> PreposicoesAbreviatura = new(StringComparer.OrdinalIgnoreCase)
        { "de", "do", "da", "dos", "das", "e" };

    /// <summary>Gera uma abreviatura aproximada a partir das iniciais do nome (ignorando
    /// preposições comuns), para agrupamentos que ainda não têm uma Abreviatura definida em
    /// Agrupamentos → Editar. Ex.: "Agrupamento de Escolas de Leiria" → "AEL".</summary>
    private static string GerarAbreviaturaAutomatica(string nome)
    {
        var iniciais = nome
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(p => !PreposicoesAbreviatura.Contains(p))
            .Select(p => char.ToUpperInvariant(p[0]))
            .ToArray();
        return iniciais.Length > 0 ? new string(iniciais) : nome;
    }

    /// <summary>Devolve o nome completo e a abreviatura a usar nos gráficos para um agrupamento
    /// (ou para "sem agrupamento", quando a intervenção não tem nenhum associado).</summary>
    private static (string Nome, string Abreviatura) NomeEAbreviatura(Agrupamento? agrupamento)
    {
        if (agrupamento == null) return ("(Sem Agrupamento)", "(S/A)");
        var abreviatura = string.IsNullOrWhiteSpace(agrupamento.Abreviatura)
            ? GerarAbreviaturaAutomatica(agrupamento.Nome)
            : agrupamento.Abreviatura;
        return (agrupamento.Nome, abreviatura);
    }

    /// <summary>Constrói o texto de legenda apresentado por baixo dos gráficos de barras por
    /// agrupamento, mapeando cada abreviatura usada no gráfico ao nome completo do agrupamento.
    /// Entradas em que a abreviatura é igual ao nome (ex.: "(Sem Agrupamento)") são omitidas,
    /// já que não precisam de tradução.</summary>
    private static string ConstruirLegendaAbreviaturas(IEnumerable<(string Agrupamento, string Abreviatura, int Total)> dados)
    {
        var pares = dados
            .Where(d => !string.Equals(d.Abreviatura, d.Agrupamento, StringComparison.OrdinalIgnoreCase))
            .Select(d => $"{d.Abreviatura} = {d.Agrupamento}");
        return string.Join("     ", pares);
    }

    /// <param name="dataReferencia">Opcional: "hoje" para efeitos do Dashboard. Usado pelo Relatório
    /// Mensal (ver RelatorioService.ComposeDocumentoMensal) para recriar o Dashboard tal como estava
    /// no ÚLTIMO DIA do mês do relatório — o "mês corrente" passa a ser o mês do relatório e as
    /// intervenções posteriores a essa data deixam de contar. Sem este parâmetro (ecrã normal da
    /// aplicação), "hoje" é a data atual. Nota: indicadores que refletem o ESTADO ATUAL (pedidos por
    /// concluir, equipamento recolhido, parque de equipamento, escolas) não têm histórico guardado e
    /// mostram sempre a situação atual.</param>
    public DashboardResumo Gerar(int ano, DateTime? dataReferencia = null)
    {
        var escolasAtivas = _db.Escolas.Where(e => e.Estado != EstadosEscola.Desativada).ToList();
        var jiIntegrados = escolasAtivas.Count(e => IsJardimInfancia(e.Tipo) && e.Integrado);
        var jiIsolados = escolasAtivas.Count(e => IsJardimInfancia(e.Tipo) && !e.Integrado);

        // Materializa os Tipos uma única vez e reaproveita-se tanto para o total de computadores
        // como para a distribuição por tipo de equipamento (gauges do Dashboard).
        // Só o parque em uso: equipamento abatido já não existe nas escolas e não deve contar
        // nos totais, nos gauges de distribuição nem no cartão "Equipamento Obsoleto".
        var todosOsTipos = _db.Equipamentos.Where(e => e.Estado != EstadosEquipamento.Abatido).Select(e => e.Tipo).ToList();
        var totalComputadores = todosOsTipos.Count(IsComputador);
        var totalComputadoresSecretaria = todosOsTipos.Count(t => string.Equals(t, "Computador de Secretária", StringComparison.OrdinalIgnoreCase));
        var totalPortateis = todosOsTipos.Count(t => string.Equals(t, "Portátil", StringComparison.OrdinalIgnoreCase));
        var totalSwitches = todosOsTipos.Count(t => string.Equals(t, "Switch", StringComparison.OrdinalIgnoreCase));
        // "Access Point" usa Contains em vez de igualdade exata pela mesma razão já corrigida em
        // Views/EquipamentosWindow.xaml.cs: o tipo configurado em Dados Fixos pode legitimamente
        // ter texto adicional a seguir (ex.: "Access Points / Antena", tal como está configurado
        // nesta instalação) — com igualdade exata, este total ficava sempre a 0, mesmo havendo
        // equipamento desse tipo.
        var totalAccessPoints = todosOsTipos.Count(t => t != null && t.Contains("Access Point", StringComparison.OrdinalIgnoreCase));
        var totalImpressoras = todosOsTipos.Count(t => string.Equals(t, "Impressora", StringComparison.OrdinalIgnoreCase));

        var recolhidosPendentesTipos = _db.EquipamentosRecolhidos
            .Where(r => r.DataEntrega == null && r.Equipamento != null)
            .Select(r => r.Equipamento!.Tipo)
            .ToList();
        var computadoresRecolhidosPendentes = recolhidosPendentesTipos.Count(IsComputador);

        var pendentesDisia = _db.EquipamentosRecolhidos.Count(r => r.DataEntrega == null);
        var hoje = (dataReferencia ?? DateTime.Today).Date;
        var limiteData = hoje.AddDays(1);
        var comLimite = dataReferencia != null;

        // (2.1) Computadores já reparados/prontos mas ainda por entregar à escola.
        var totalComputadoresAguardamEntrega = _db.Equipamentos
            .Where(e => e.Estado == EstadosEquipamento.AguardaEntrega)
            .Select(e => e.Tipo).ToList().Count(IsComputador);

        // A classificação de obsolescência é uma propriedade calculada em memória (não traduzível
        // para SQL), por isso é preciso materializar a lista antes de a usar no Count().
        var totalObsoleto = _db.Equipamentos.Where(e => e.Estado != EstadosEquipamento.Abatido).ToList()
            .Count(e => e.Obsolescencia.Nivel == NivelObsolescencia.Obsoleto);

        // Intervenções "Canceladas" não foram efetivamente executadas, pelo que não devem
        // contar para nenhum dos totais/estatísticas de intervenções do dashboard.
        var intervencoesValidas = _db.Intervencoes.Where(i => i.Estado != EstadoIntervencao.Cancelada);
        if (comLimite)
            intervencoesValidas = intervencoesValidas.Where(i => i.Data < limiteData);

        // Enquanto só existirem intervenções válidas do ano do dashboard (o histórico começa este
        // ano), "Ano Corrente" e "Total Histórico" são o mesmo universo — mostra-se o mesmo valor nos
        // dois cartões, tal como no Relatório de Atividades mensal (ver RelatorioMensalPdfService).
        // Evita a discrepância causada por registos com data inválida (ex.: importados do Excel como
        // 18/01/1900 quando a célula só tinha o dia), que contavam para o histórico mas não para o
        // ano. Quando passarem a existir intervenções de outros anos (>= 2000), volta a contar-se só
        // o ano selecionado.
        var totalIntervencoesHistorico = intervencoesValidas.Count();
        var existemOutrosAnos = intervencoesValidas.Any(i => i.Data.Year >= 2000 && i.Data.Year != ano);
        var totalIntervencoesAno = existemOutrosAnos
            ? intervencoesValidas.Count(i => i.Data.Year == ano)
            : totalIntervencoesHistorico;

        // Usado para resolver Nome/Abreviatura a partir do AgrupamentoId nos gráficos por agrupamento.
        var agrupamentosPorId = _db.Agrupamentos.ToList().ToDictionary(a => a.Id);

        var resumo = new DashboardResumo
        {
            TotalAgrupamentos = _db.Agrupamentos.Count(),
            TotalEscolas = escolasAtivas.Count,
            TotalEdificios = escolasAtivas.Count - jiIntegrados,
            TotalJiIntegrados = jiIntegrados,
            TotalJiIsolados = jiIsolados,
            PedidosPendentes = _db.PedidosIntervencao.Count(p => p.Estado == EstadoPedido.Pendente),
            PedidosNaoConcluidos = _db.PedidosIntervencao.Count(p =>
                p.Estado == EstadoPedido.Pendente ||
                p.Estado == EstadoPedido.EmEspera ||
                p.Estado == EstadoPedido.EmAndamento),
            TotalIntervencoesGlobal = totalIntervencoesHistorico,
            // "Ano"/"Mes" nas queries abaixo usam sempre Data.Year/Data.Month, nunca os campos
            // desnormalizados Intervencao.Ano/Intervencao.Mes diretamente — mesmo depois de
            // corrigidos numa migração (ver SchemaUpgrade.RecalcularAnoMesAPartirDaData), continuar
            // a usá-los aqui deixava o resultado dependente de esses campos terem sido sempre bem
            // sincronizados a partir de Data em CADA sítio que grava uma Intervencao, incluindo
            // caminhos futuros que se esqueçam de o fazer. Usar Data.Year/Data.Month elimina esse
            // risco de vez: o EF Core traduz para SQL a apontar sempre para a mesma coluna Data que
            // já é a fonte de verdade, nunca podendo divergir dela.
            TotalIntervencoesAnoCorrente = totalIntervencoesAno,
            TotalIntervencoesMesCorrente = intervencoesValidas.Count(i => i.Data.Year == hoje.Year && i.Data.Month == hoje.Month),
            TotalComputadores = totalComputadores,
            TotalComputadoresRecolhidos = computadoresRecolhidosPendentes,
            TotalEquipamentoGeral = todosOsTipos.Count,
            TotalComputadoresSecretaria = totalComputadoresSecretaria,
            TotalPortateis = totalPortateis,
            TotalSwitches = totalSwitches,
            TotalAccessPoints = totalAccessPoints,
            TotalImpressoras = totalImpressoras,
            TotalComputadoresAguardamEntrega = totalComputadoresAguardamEntrega,
            TotalEquipamentoObsoleto = totalObsoleto,
            PendentesEscola = _db.PedidosIntervencao.Count(p => p.Estado == EstadoPedido.Pendente),
            PendentesDisia = pendentesDisia,
            PendentesAtividadesDisia = _db.AtividadesDisia.Count(a =>
                            a.Estado == EstadoIntervencao.Pendente ||
                            a.Estado == EstadoIntervencao.EmProgresso ||
                            a.Estado == EstadoIntervencao.EmEspera),
            AtividadesDisiaNaoConcluidas = _db.AtividadesDisia.Count(a =>
                a.Estado == EstadoIntervencao.Pendente ||
                a.Estado == EstadoIntervencao.EmProgresso ||
                a.Estado == EstadoIntervencao.EmEspera)
        };

        // Diagnóstico: TotalIntervencoesGlobal (todas as válidas) e TotalIntervencoesAnoCorrente
        // (Data.Year == ano, acima) continuam a não bater certo (ex.: 163 vs 162) mesmo depois de
        // deixar de depender dos campos desnormalizados Ano/Mes — o que descarta esses campos como
        // causa. Em vez de continuar a tentar adivinhar a causa às cegas, identifica-se aqui
        // exatamente QUAL intervenção fica de fora, por subtração de conjuntos de Ids (não
        // "Data.Year != ano" diretamente): em SQL, uma comparação com um valor NULL nunca dá
        // verdadeiro nem em "=" nem em "!=", por isso, se a causa for uma "Data" nula/inválida
        // nessa linha (a explicação mais plausível agora, já que sobreviveu a duas trocas de
        // critério de comparação sem mudar nada), "!=" também não a apanharia — a subtração de
        // conjuntos apanha sempre, seja qual for a causa real. A projeção abaixo lê só Id/Descrição
        // /Escola, nunca "Data" diretamente, para não arriscar uma exceção ao ler uma "Data"
        // inválida dessa linha.
        var idsTodasValidas = intervencoesValidas.Select(i => i.Id).ToHashSet();
        var idsDoAnoCorrente = intervencoesValidas.Where(i => i.Data.Year == ano).Select(i => i.Id).ToHashSet();
        var idsForaDoAnoCorrente = idsTodasValidas.Except(idsDoAnoCorrente).ToList();

        if (idsForaDoAnoCorrente.Count > 0)
        {
            resumo.IntervencoesForaDoAnoCorrente = _db.Intervencoes
                .Where(i => idsForaDoAnoCorrente.Contains(i.Id))
                .Select(i => new { i.Id, i.Descricao, EscolaNome = i.Escola != null ? i.Escola.Nome : null })
                .ToList()
                .Select(x => $"Id {x.Id}: \"{x.Descricao}\" — Escola: {x.EscolaNome ?? "(sem escola)"}")
                .ToList();
        }

        // Agrupamento mais intervencionado de sempre
        var porAgrupamentoGlobal = intervencoesValidas
            .Include(i => i.Agrupamento)
            .GroupBy(i => i.Agrupamento == null ? "(Sem Agrupamento)" : i.Agrupamento.Nome)
            .Select(g => new { Agrupamento = g.Key, Total = g.Count() })
            .OrderByDescending(g => g.Total)
            .ToList();
        var topAgrupamento = porAgrupamentoGlobal.FirstOrDefault();
        resumo.AgrupamentoMaisIntervencionado = topAgrupamento?.Agrupamento;
        resumo.AgrupamentoMaisIntervencionadoTotal = topAgrupamento?.Total ?? 0;

        // Escola mais intervencionada de sempre
        var porEscolaGlobal = intervencoesValidas
            .Include(i => i.Escola)
            .GroupBy(i => i.Escola!.Nome)
            .Select(g => new { Escola = g.Key, Total = g.Count() })
            .OrderByDescending(g => g.Total)
            .ToList();
        var topEscola = porEscolaGlobal.FirstOrDefault();
        resumo.EscolaMaisIntervencionada = topEscola?.Escola;
        resumo.EscolaMaisIntervencionadaTotal = topEscola?.Total ?? 0;

        // Intervenções por mês (ano corrente)
        var porMes = intervencoesValidas
            .Where(i => i.Data.Year == ano)
            .GroupBy(i => i.Data.Month)
            .Select(g => new { Mes = g.Key, Total = g.Count() })
            .ToDictionary(g => g.Mes, g => g.Total);

        for (var m = 1; m <= 12; m++)
            resumo.IntervencoesPorMesAnoCorrente.Add((NomesMeses[m - 1], porMes.GetValueOrDefault(m, 0)));

        // Intervenções por categoria (global)
        var categorias = _db.CategoriasIntervencao.ToList();
        foreach (var cat in categorias)
        {
            var total = _db.IntervencaoCategorias.Count(ic =>
                ic.CategoriaIntervencaoId == cat.Id && ic.Intervencao!.Estado != EstadoIntervencao.Cancelada &&
                (!comLimite || ic.Intervencao.Data < limiteData));
            resumo.IntervencoesPorCategoria.Add((cat.Nome, total, cat.CorHex));
        }

        // (2.3) Intervenções por categoria — mês corrente
        foreach (var cat in categorias)
        {
            var total = _db.IntervencaoCategorias.Count(ic =>
                ic.CategoriaIntervencaoId == cat.Id &&
                ic.Intervencao!.Estado != EstadoIntervencao.Cancelada &&
                ic.Intervencao.Data.Year == hoje.Year && ic.Intervencao.Data.Month == hoje.Month);
            resumo.IntervencoesPorCategoriaMesCorrente.Add((cat.Nome, total, cat.CorHex));
        }

        // Intervenções por agrupamento - mês corrente
        var porAgrupamentoMes = intervencoesValidas
            .Where(i => i.Data.Year == hoje.Year && i.Data.Month == hoje.Month)
            .GroupBy(i => i.AgrupamentoId)
            .Select(g => new { AgrupamentoId = g.Key, Total = g.Count() })
            .ToList();
        resumo.IntervencoesPorAgrupamentoMesCorrente = porAgrupamentoMes
            .Select(x =>
            {
                var agrupamento = x.AgrupamentoId.HasValue && agrupamentosPorId.TryGetValue(x.AgrupamentoId.Value, out var a) ? a : null;
                var (nome, abreviatura) = NomeEAbreviatura(agrupamento);
                return (nome, abreviatura, x.Total);
            })
            .OrderByDescending(x => x.Total)
            .ToList();

        // Intervenções por agrupamento - ano corrente
        var porAgrupamentoAno = intervencoesValidas
            .Where(i => i.Data.Year == ano)
            .GroupBy(i => i.AgrupamentoId)
            .Select(g => new { AgrupamentoId = g.Key, Total = g.Count() })
            .ToList();
        resumo.IntervencoesPorAgrupamentoAnoCorrente = porAgrupamentoAno
            .Select(x =>
            {
                var agrupamento = x.AgrupamentoId.HasValue && agrupamentosPorId.TryGetValue(x.AgrupamentoId.Value, out var a) ? a : null;
                var (nome, abreviatura) = NomeEAbreviatura(agrupamento);
                return (nome, abreviatura, x.Total);
            })
            .OrderByDescending(x => x.Total)
            .ToList();

        // (2.5) Intervenções por categoria, por agrupamento — total anual e mês corrente.
        // Reaproveita a lista/ordem de agrupamentos já calculada acima para os gráficos simples,
        // para que o eixo dos gráficos de barras por categoria fique consistente com eles.
        void PreencherCategoriaPorAgrupamento(
            IReadOnlyList<(string Agrupamento, string Abreviatura, int Total)> agrupamentosOrdenados,
            IQueryable<IntervencaoCategoria> baseQuery,
            List<string> destinoAbreviaturas, out string legenda,
            List<(string Categoria, string Cor, List<int> Totais)> destinoSeries)
        {
            destinoAbreviaturas.AddRange(agrupamentosOrdenados.Select(a => a.Abreviatura));
            legenda = ConstruirLegendaAbreviaturas(agrupamentosOrdenados);

            var contagens = baseQuery
                .GroupBy(ic => new { ic.CategoriaIntervencaoId, ic.Intervencao!.AgrupamentoId })
                .Select(g => new { g.Key.CategoriaIntervencaoId, g.Key.AgrupamentoId, Total = g.Count() })
                .ToList();

            foreach (var cat in categorias)
            {
                var totais = new List<int>();
                foreach (var agr in agrupamentosOrdenados)
                {
                    // Reconstrói o Id do agrupamento a partir do nome (já resolvido acima) para
                    // procurar na tabela de contagens; "(Sem Agrupamento)" corresponde a AgrupamentoId nulo.
                    var idAgrupamento = agrupamentosPorId.Values
                        .FirstOrDefault(a => a.Nome == agr.Agrupamento)?.Id;
                    var total = contagens.FirstOrDefault(c =>
                        c.CategoriaIntervencaoId == cat.Id && c.AgrupamentoId == idAgrupamento)?.Total ?? 0;
                    totais.Add(total);
                }
                destinoSeries.Add((cat.Nome, cat.CorHex, totais));
            }
        }

        PreencherCategoriaPorAgrupamento(
            resumo.IntervencoesPorAgrupamentoAnoCorrente,
            _db.IntervencaoCategorias.Where(ic => ic.Intervencao!.Estado != EstadoIntervencao.Cancelada && ic.Intervencao.Data.Year == ano &&
                (!comLimite || ic.Intervencao.Data < limiteData)),
            resumo.AgrupamentosAbreviaturasAno, out var legendaAno, resumo.IntervencoesPorCategoriaEAgrupamentoAno);
        resumo.LegendaAgrupamentosAno = legendaAno;

        PreencherCategoriaPorAgrupamento(
            resumo.IntervencoesPorAgrupamentoMesCorrente,
            _db.IntervencaoCategorias.Where(ic => ic.Intervencao!.Estado != EstadoIntervencao.Cancelada &&
                ic.Intervencao.Data.Year == hoje.Year && ic.Intervencao.Data.Month == hoje.Month),
            resumo.AgrupamentosAbreviaturasMes, out var legendaMes, resumo.IntervencoesPorCategoriaEAgrupamentoMes);
        resumo.LegendaAgrupamentosMes = legendaMes;

        return resumo;
    }
}
