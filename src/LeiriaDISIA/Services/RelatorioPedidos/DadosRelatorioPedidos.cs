using LeiriaDISIA.Services.RelatorioAnual;

namespace LeiriaDISIA.Services.RelatorioPedidos;

/// <summary>
/// Números do relatório mensal do módulo de Pedidos de Intervenção (ver
/// <see cref="RelatorioPedidosColetor"/>). Usado pelo relatório próprio dos pedidos
/// (<see cref="RelatorioPedidosPdf"/>) e, em resumo, pelo Relatório Mensal de Atividades.
/// Conta só o que aconteceu até ao fim do mês (ou até hoje, no mês em curso).
/// </summary>
public class DadosRelatorioPedidos
{
    public int Ano { get; set; }
    public int Mes { get; set; }
    public DateTime DataReferencia { get; set; }
    public DateTime DataGeracao { get; set; } = DateTime.Now;
    public string Autor { get; set; } = "";
    public string Divisao { get; set; } = "";
    public string Telefone { get; set; } = "";
    public string Email { get; set; } = "";

    // ---- Fluxo do mês ----
    /// <summary>Pedidos em aberto no início do mês (último dia do mês anterior).</summary>
    public int EmAbertoInicio { get; set; }
    public int Recebidos { get; set; }
    /// <summary>Concluídos no mês (pela data de conclusão), qualquer que seja a data do pedido.</summary>
    public int ConcluidosNoMes { get; set; }
    /// <summary>Dos concluídos no mês, os que tinham sido feitos em meses anteriores.</summary>
    public int ConcluidosDeMesesAnteriores { get; set; }
    public int CanceladosDoMes { get; set; }
    public int EmAbertoFim { get; set; }
    /// <summary>Ajuste para o fluxo bater certo (registos com datas incompletas); normalmente 0.</summary>
    public int AjusteFluxo => EmAbertoInicio + Recebidos - ConcluidosNoMes - CanceladosDoMes - EmAbertoFim;

    public int DoMesConcluidos { get; set; }
    public int DoMesEmAberto { get; set; }
    public int RecebidosMesAnterior { get; set; }
    public int ComNumeroSiga { get; set; }
    public int RecebidosAno { get; set; }
    public int ComNumeroSigaAno { get; set; }
    public int ConcluidosAno { get; set; }

    /// <summary>Estado atual dos pedidos feitos no mês.</summary>
    public List<ItemValorCor> EstadoPedidosDoMes { get; set; } = new();
    /// <summary>Pedidos em aberto no fim do mês, por estado.</summary>
    public List<ItemValorCor> EmAbertoPorEstado { get; set; } = new();
    /// <summary>Pedidos em aberto no fim do mês por tempo em aberto.</summary>
    public List<ItemValor> EmAbertoPorIdade { get; set; } = new();

    // ---- Tempos ----
    public double? TempoMedioMes { get; set; }
    public double? TempoMedioMesAnterior { get; set; }
    public double? TempoMedioAno { get; set; }
    public double? TempoMedianoConcluidosNoMes { get; set; }
    public double? TempoMedioConcluidosNoMes { get; set; }
    public double PctAte7Dias { get; set; }
    public List<ItemValor> DistribuicaoTempos { get; set; } = new();

    // ---- Ano ----
    public int[] RecebidosPorMes { get; set; } = new int[12];
    public int[] ConcluidosPorMes { get; set; } = new int[12];
    public int[] EmAbertoFimPorMes { get; set; } = new int[12];
    public double?[] TempoMedioPorMes { get; set; } = new double?[12];

    // ---- Distribuição ----
    public List<ItemValor> PorAgrupamento { get; set; } = new();
    public List<ItemValor> EscolasComMaisPedidos { get; set; } = new();

    // ---- Listas ----
    public List<PedidoLinha> Concluidos { get; set; } = new();
    public List<PedidoLinha> EmAberto { get; set; } = new();
}

public class PedidoLinha
{
    public DateTime DataPedido { get; set; }
    public DateTime? DataConclusao { get; set; }
    public string Escola { get; set; } = "";
    public string Agrupamento { get; set; } = "";
    public string Razao { get; set; } = "";
    public string Estado { get; set; } = "";
    public string CorEstado { get; set; } = "#64748B";
    public int Dias { get; set; }
    public int DiasEspera { get; set; }
    public string NumeroSiga { get; set; } = "";
    public string Motivo { get; set; } = "";
    /// <summary>Pedido concluído neste mês mas feito num mês anterior.</summary>
    public bool DeMesAnterior { get; set; }
}
