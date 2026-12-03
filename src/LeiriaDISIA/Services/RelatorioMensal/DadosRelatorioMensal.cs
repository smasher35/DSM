using LeiriaDISIA.Services.RelatorioAnual;

namespace LeiriaDISIA.Services.RelatorioMensal;

/// <summary>
/// Todos os números do Relatório Mensal de Atividades, já agregados por
/// <see cref="RelatorioMensalColetor"/>. O PDF (<see cref="RelatorioMensalPdf"/>) desenha apenas a
/// partir destes dados, sem acesso à base de dados. Os totais contam só o que aconteceu até ao fim
/// do mês do relatório (um relatório de novembro gerado em dezembro não inclui dezembro).
/// </summary>
public class DadosRelatorioMensal
{
    public int Ano { get; set; }
    public int Mes { get; set; }
    public DateTime DataGeracao { get; set; } = DateTime.Now;
    /// <summary>Último dia considerado: o fim do mês ou, para o mês em curso, o dia de hoje.</summary>
    public DateTime DataReferencia { get; set; }
    public string Autor { get; set; } = "";
    public string Divisao { get; set; } = "";
    public string Telefone { get; set; } = "";
    public string Email { get; set; } = "";

    /// <summary>Dezembro: o relatório inclui a retrospetiva completa do ano.</summary>
    public bool FechoDoAno => Mes == 12;

    // ================= Intervenções do mês =================
    public int Intervencoes { get; set; }
    public int IntervencoesFechadas { get; set; }
    public int EscolasApoiadas { get; set; }
    public int AgrupamentosEnvolvidos { get; set; }
    public int DiasNoTerreno { get; set; }
    public int Deslocacoes { get; set; }
    public double KmEstimados { get; set; }
    public int AreasIntervencionadas { get; set; }
    public int ComPedidoOrigem { get; set; }
    public int TotalEdificios { get; set; }
    public int TotalAgrupamentos { get; set; }

    /// <summary>Intervenções por dia do mês (índice 0 = dia 1).</summary>
    public int[] IntervencoesPorDia { get; set; } = Array.Empty<int>();
    /// <summary>Atividades DISIA (registos) por dia do mês.</summary>
    public int[] DisiaPorDia { get; set; } = Array.Empty<int>();
    /// <summary>Intervenções por dia útil (0 = segunda … 4 = sexta).</summary>
    public int[] PorDiaSemana { get; set; } = new int[5];

    public List<AgrupamentoMes> Agrupamentos { get; set; } = new();
    public List<ItemValorCor> Categorias { get; set; } = new();
    public List<EscolaMes> EscolasDoMes { get; set; } = new();
    /// <summary>Todas as escolas ativas com coordenadas, para o mapa.</summary>
    public List<PontoEscola> Pontos { get; set; } = new();

    // ================= Comparação =================
    public int IntervencoesMesAnterior { get; set; }
    public int DisiaMesAnterior { get; set; }
    public int PedidosMesAnterior { get; set; }
    public int SigaMesAnterior { get; set; }
    public int EscolasMesAnterior { get; set; }
    /// <summary>Média mensal de intervenções no ano, até ao mês do relatório (inclusive).</summary>
    public double MediaMensalIntervencoes { get; set; }

    // ================= Pedidos =================
    public int PedidosRecebidos { get; set; }
    public int PedidosConcluidosNoMes { get; set; }
    public int PedidosDoMesEmAberto { get; set; }
    public int PedidosDoMesCancelados { get; set; }
    public int PedidosEmAbertoFimMes { get; set; }
    public double? TempoMedioMes { get; set; }
    public double? TempoMedioMesAnterior { get; set; }
    public double? TempoMedioAno { get; set; }
    public List<ItemValor> TemposConclusaoMes { get; set; } = new();
    /// <summary>Resumo do relatório do módulo de Pedidos (fluxo do mês, pedidos em aberto, origem SIGA).</summary>
    public LeiriaDISIA.Services.RelatorioPedidos.DadosRelatorioPedidos? ResumoPedidos { get; set; }
    public int[] PedidosRecebidosPorMes { get; set; } = new int[12];
    public int[] PedidosConcluidosPorMes { get; set; } = new int[12];

    // ================= Equipamento =================
    public int NovosEntregues { get; set; }
    public int EscolasComNovos { get; set; }
    public List<ItemValor> NovosPorTipo { get; set; } = new();
    public int Recolhas { get; set; }
    public int EntreguesNoMes { get; set; }
    public int AbatesNoMes { get; set; }
    public int PendentesReparacao { get; set; }
    public int ParqueTotal { get; set; }

    // ================= SIGA =================
    public int SigaTipificacao { get; set; }
    public int SigaEstado { get; set; }
    public int SigaPasswords { get; set; }
    public int SigaUtilizadores { get; set; }
    public int SigaTotal => SigaTipificacao + SigaEstado + SigaPasswords + SigaUtilizadores;
    public List<DadosSigaMes> SigaPorMes { get; set; } = new();

    // ================= Atividades DISIA =================
    public List<AtividadeMes> Atividades { get; set; } = new();
    public int DisiaServicos => Atividades.Sum(a => Math.Max(1, a.Quantidade));
    public List<ItemValorCor> DisiaPorCategoria { get; set; } = new();

    // ================= Ano (acumulado até ao mês do relatório) =================
    public int[] IntervencoesPorMesAno { get; set; } = new int[12];
    public int[] DisiaPorMesAno { get; set; } = new int[12];
    public int[] EscolasPorMesAno { get; set; } = new int[12];
    public int IntervencoesAno { get; set; }
    public int EscolasApoiadasAno { get; set; }
    public int DisiaAno { get; set; }
    public int PedidosAno { get; set; }
    public int PedidosConcluidosAno { get; set; }
    public int SigaAno => SigaPorMes.Sum(s => s.Total);
    public int NovosEntreguesAno { get; set; }
    public int DiasNoTerrenoAno { get; set; }
    public double KmEstimadosAno { get; set; }
    public List<ItemValorCor> CategoriasAno { get; set; } = new();
    public List<AgrupamentoAno> AgrupamentosAno { get; set; } = new();
    public List<EscolaMes> TopEscolasAno { get; set; } = new();
    public DateTime? DiaComMaisIntervencoes { get; set; }
    public int MaximoIntervencoesNumDia { get; set; }

    // ================= Reflexão crítica =================
    public string? TextoBalanco { get; set; }
    public string? TextoDesafios { get; set; }
    public string? TextoPropostas { get; set; }
    public string? TextoNotaFinal { get; set; }

    // ================= Anexo: Dashboard =================
    public byte[]? DashKpis { get; set; }
    public byte[]? DashGauges { get; set; }
    public byte[]? DashPorMes { get; set; }
    public byte[]? DashCategoriaAno { get; set; }
    public byte[]? DashCategoriaMes { get; set; }
    public bool TemDashboard => DashKpis is { Length: > 0 } || DashGauges is { Length: > 0 } || DashPorMes is { Length: > 0 }
                                || DashCategoriaAno is { Length: > 0 } || DashCategoriaMes is { Length: > 0 };
}

public class AgrupamentoMes
{
    public string Nome { get; set; } = "";
    public string Abreviatura { get; set; } = "";
    public int Total { get; set; }
    public int Fechadas { get; set; }
    public int Pendentes { get; set; }
    public int EmProgresso { get; set; }
    public int EmEspera { get; set; }
    public int EscolasApoiadas { get; set; }
    public int EscolasNoAgrupamento { get; set; }
    /// <summary>Intervenções com cada categoria (mesma ordem de <see cref="DadosRelatorioMensal.Categorias"/>).</summary>
    public int[] PorCategoria { get; set; } = Array.Empty<int>();
}

public class AgrupamentoAno
{
    public string Abreviatura { get; set; } = "";
    public string Nome { get; set; } = "";
    public int[] PorMes { get; set; } = new int[12];
    public int Total => PorMes.Sum();
}

public class EscolaMes
{
    public string Nome { get; set; } = "";
    public string Agrupamento { get; set; } = "";
    public int Intervencoes { get; set; }
    public string Areas { get; set; } = "";
    public DateTime UltimaIntervencao { get; set; }
}

public class PontoEscola
{
    public string Nome { get; set; } = "";
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public int IntervencoesMes { get; set; }
    public int IntervencoesAno { get; set; }
}

public class AtividadeMes
{
    public DateTime Data { get; set; }
    public string Categoria { get; set; } = "";
    public string Cor { get; set; } = "#64748B";
    public string Local { get; set; } = "";
    public string Descricao { get; set; } = "";
    public int Quantidade { get; set; } = 1;
    public string Estado { get; set; } = "";
}
