using LeiriaDISIA.Services.RelatorioAnual;

namespace LeiriaDISIA.Services.RelatorioPedidos;

/// <summary>Dados do Guia de Visitas (relatório do módulo Pedidos, para levar nas deslocações às escolas).</summary>
public class GuiaVisitasDados
{
    public DateTime DataGeracao { get; set; } = DateTime.Now;
    public string Autor { get; set; } = "";
    public string Divisao { get; set; } = "";
    public List<EscolaVisita> Escolas { get; set; } = new();
    public int TotalPedidos => Escolas.Sum(e => e.Pedidos.Count);
    public int MinutosEstimados => Escolas.Sum(e => e.Pedidos.Sum(p => p.DuracaoMinutos ?? 0));
    public int PedidosSemDuracao => Escolas.Sum(e => e.Pedidos.Count(p => p.DuracaoMinutos == null));
    public int ItensParaLevar => Escolas.Sum(e => e.ParaLevar.Count);
}

public class EscolaVisita
{
    public int Numero { get; set; }
    public string Nome { get; set; } = "";
    public string Tipo { get; set; } = "";
    public string Agrupamento { get; set; } = "";
    public string AgrupamentoNome { get; set; } = "";
    public string ContactoAgrupamento { get; set; } = "";
    public string Morada { get; set; } = "";
    public string CodigoPostalLocalidade { get; set; } = "";
    public string Freguesia { get; set; } = "";
    public string Telefone { get; set; } = "";
    public string Email { get; set; } = "";
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public double? DistanciaKm { get; set; }
    public string Infraestrutura { get; set; } = "";
    public List<ContactoVisita> Contactos { get; set; } = new();
    public List<ItemValor> Parque { get; set; } = new();
    public List<ItemLevar> ParaLevar { get; set; } = new();
    public List<ItemLevar> EmReparacao { get; set; } = new();
    public DateTime? UltimaIntervencao { get; set; }
    public string UltimaIntervencaoResumo { get; set; } = "";
    public List<PedidoVisita> Pedidos { get; set; } = new();
}

public class ContactoVisita
{
    public string Nome { get; set; } = "";
    public string Funcao { get; set; } = "";
    public string Telefones { get; set; } = "";
    public string Email { get; set; } = "";
}

public class ItemLevar
{
    public string Descricao { get; set; } = "";
    public string Detalhe { get; set; } = "";
}

public class PedidoVisita
{
    public DateTime DataPedido { get; set; }
    public int DiasEmAberto { get; set; }
    public string Estado { get; set; } = "";
    public string CorEstado { get; set; } = "#64748B";
    public bool EmAberto { get; set; }
    public string NumeroSiga { get; set; } = "";
    public string Solicitante { get; set; } = "";
    public string ContactoSolicitante { get; set; } = "";
    public string Razao { get; set; } = "";
    public string Motivo { get; set; } = "";
    public string Observacoes { get; set; } = "";
    public int? DuracaoMinutos { get; set; }
    public string Prioridade { get; set; } = "";
    public bool ObrigatorioNaRota { get; set; }
}
