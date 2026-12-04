namespace LeiriaDISIA.Services.Dashboard;

/// <summary>
/// Dados do Centro de Controlo (disposição larga do Dashboard, ver
/// <see cref="CentroControloService"/> e <see cref="CentroControloHtml"/>). Serializados em JSON
/// com nomes em camelCase — os mesmos que o modelo HTML usa (ex.: IntervMes → D.intervMes).
/// </summary>
public class CentroControloDados
{
    public string RefTexto { get; set; } = "";
    public string Hora { get; set; } = "";
    public int Ano { get; set; }
    public int MesNum { get; set; }
    public string MesNome { get; set; } = "";
    public string MesAnteriorNome { get; set; } = "";
    public int MesesDecorridos { get; set; }
    public int DiaHoje { get; set; }
    /// <summary>False enquanto o mês corrente não termina: as comparações usam então o mesmo
    /// período do mês anterior (do dia 1 até ao dia de hoje) e a média só conta meses completos.</summary>
    public bool MesCompleto { get; set; }
    public int IntervMesAntParcial { get; set; }
    public int DisiaAntParcial { get; set; }

    public int TotalHistorico { get; set; }
    /// <summary>v16.44: intervenções não contadas no histórico por terem data inválida (ex.:
    /// importada como 1900) ou futura — mostradas como "por rever" na faixa de números.</summary>
    public int HistoricoPorRever { get; set; }
    public int IntervAno { get; set; }
    public int IntervMes { get; set; }
    public int IntervMesAnt { get; set; }
    public int[] PorMes { get; set; } = new int[12];
    public int[] PorDia { get; set; } = Array.Empty<int>();
    public int[] DisiaPorDia { get; set; } = Array.Empty<int>();
    public int[] DisiaPorMes { get; set; } = new int[12];
    public double[] KmPorMes { get; set; } = new double[12];
    public int EscolasAno { get; set; }
    public int EscolasMes { get; set; }
    public int EscolasAtivas { get; set; }
    public int Edificios { get; set; }
    public int Agrupamentos { get; set; }
    public int JiIntegrados { get; set; }
    public int JiIsolados { get; set; }

    public List<ItemCor> CatAno { get; set; } = new();
    public List<ItemCor> CatMes { get; set; } = new();
    public List<AgrupamentoAnoCc> AgrAno { get; set; } = new();
    public List<PontoCc> Pontos { get; set; } = new();
    public List<FreguesiaCc> Freg { get; set; } = new();
    public List<EscolaCc> TopEscolas { get; set; } = new();
    public PedidosCc Ped { get; set; } = new();

    public int DisiaMes { get; set; }
    public int DisiaAnt { get; set; }
    public List<ItemCor> DisiaCat { get; set; } = new();
    public List<AtividadeCc> DisiaRecentes { get; set; } = new();
    public SigaCc Siga { get; set; } = new();

    public ParqueCc Parque { get; set; } = new();
    public DiscosCc Discos { get; set; } = new();
    public ObsoCc Obso { get; set; } = new();
    public int Recolhidos { get; set; }
    public int Aguardam { get; set; }
    public double KmMes { get; set; }
    public double KmAno { get; set; }
    public int DiasMes { get; set; }

    // ---- Informação das disposições clássicas, mantida nas vistas Normal e Compacta ----
    public int PedidosNaoConcluidos { get; set; }
    public int AtividadesNaoConcluidas { get; set; }
    public int PendentesEscola { get; set; }
    public int PendentesDisia { get; set; }
    public int PendentesAtividadesDisia { get; set; }
    public int Obsoletos { get; set; }
    public EscolaCc TopEscolaSempre { get; set; } = new();
    public EscolaCc TopAgrupamentoSempre { get; set; } = new();
    public CategoriasAgrupamentoCc CatAgrAno { get; set; } = new();
    public CategoriasAgrupamentoCc CatAgrMes { get; set; } = new();
}

/// <summary>Intervenções por categoria e por agrupamento (barras empilhadas): uma série por
/// categoria, com os totais alinhados com <see cref="Agr"/>.</summary>
public class CategoriasAgrupamentoCc
{
    public List<string> Agr { get; set; } = new();
    public List<SerieCc> Series { get; set; } = new();
}

public class SerieCc
{
    public string N { get; set; } = "";
    public string Cor { get; set; } = "#64748B";
    public List<int> V { get; set; } = new();
}

public class ItemCor
{
    public string N { get; set; } = "";
    public int V { get; set; }
    public string Cor { get; set; } = "#64748B";
}

public class AgrupamentoAnoCc
{
    public string A { get; set; } = "";
    public int V { get; set; }
    public int[] Pm { get; set; } = new int[12];
}

public class PontoCc
{
    public double Lat { get; set; }
    public double Lon { get; set; }
    public int Ano { get; set; }
    public int Mes { get; set; }
    public string N { get; set; } = "";
}

public class FreguesiaCc
{
    public string Nome { get; set; } = "";
    /// <summary>Contorno em pares longitude/latitude, num só vetor.</summary>
    public double[] C { get; set; } = Array.Empty<double>();
}

public class EscolaCc
{
    public string N { get; set; } = "";
    public string A { get; set; } = "";
    public int V { get; set; }
}

public class PedidosCc
{
    public int Inicio { get; set; }
    public int Rec { get; set; }
    public int Concl { get; set; }
    public int Fim { get; set; }
    public double? TmMes { get; set; }
    /// <summary>v16.44: tempo médio e mediana dos pedidos CONCLUÍDOS no mês (a mesma população do
    /// anel "até 7 dias"); TmMes é dos pedidos FEITOS no mês — misturá-los dava números incoerentes.</summary>
    public double? TmConcl { get; set; }
    public double? Mediana { get; set; }
    public double? TmAnt { get; set; }
    public double? TmAno { get; set; }
    public double? Pct7 { get; set; }
    public int[] AbertoPorMes { get; set; } = new int[12];
    public List<PedidoCc> Abertos { get; set; } = new();
    public List<ItemCor> Idade { get; set; } = new();
}

public class PedidoCc
{
    public string D { get; set; } = "";
    public string E { get; set; } = "";
    public string Est { get; set; } = "";
    public string Cor { get; set; } = "#64748B";
    public int Dias { get; set; }
    public string R { get; set; } = "";
}

public class AtividadeCc
{
    public string D { get; set; } = "";
    public string L { get; set; } = "";
    public string T { get; set; } = "";
    public string Cor { get; set; } = "#64748B";
}

public class SigaCc
{
    public int Tip { get; set; }
    public int Est { get; set; }
    public int Pw { get; set; }
    public int Ut { get; set; }
}

public class ParqueCc
{
    public int Total { get; set; }
    public int Computadores { get; set; }
    public int Secretaria { get; set; }
    public int Portateis { get; set; }
    public int Projetores { get; set; }
    public int Monitores { get; set; }
    public int Impressoras { get; set; }
    public int Ap { get; set; }
    public int Switches { get; set; }
}

public class DiscosCc
{
    public int Hdd { get; set; }
    public int Ssd { get; set; }
    public int Nvme { get; set; }
}

public class ObsoCc
{
    public int Atual { get; set; }
    public int Monit { get; set; }
    public int Obsoleto { get; set; }
    public int Sem { get; set; }
}
