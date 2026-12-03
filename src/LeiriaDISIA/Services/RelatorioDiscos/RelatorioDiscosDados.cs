namespace LeiriaDISIA.Services.RelatorioDiscos;

/// <summary>
/// Dados do relatório "Diagnóstico de Armazenamento do Parque Informático" (discos HDD vs SSD/NVMe),
/// já agregados por <see cref="RelatorioDiscosColetor"/>. O PDF (<see cref="RelatorioDiscosPdf"/>)
/// desenha apenas a partir destes dados, sem acesso à base de dados — o que permite gerar e rever o
/// relatório fora da aplicação.
/// </summary>
public class RelatorioDiscosDados
{
    public DateTime DataGeracao { get; set; } = DateTime.Now;
    public string Autor { get; set; } = "";
    public string Divisao { get; set; } = "";
    public string Telefone { get; set; } = "";
    public string Email { get; set; } = "";

    /// <summary>Mostra o aviso de que o parque ainda não está todo inventariado.</summary>
    public bool InventarioEmCurso { get; set; } = true;

    // ---- Totais ----
    public int Total { get; set; }
    public int Hdd { get; set; }
    public int Ssd { get; set; }
    public int Nvme { get; set; }
    public int SemInformacao { get; set; }
    public int Rapidos => Ssd + Nvme;
    public int ComInformacao => Hdd + Ssd + Nvme;

    public int EscolasComComputadores { get; set; }
    public int EscolasComHdd { get; set; }
    public int AgrupamentosComHdd { get; set; }

    // ---- Distribuições (cada linha: nº de HDD / SSD / NVMe / sem informação) ----
    public List<LinhaDiscos> PorTipo { get; set; } = new();
    public List<LinhaDiscos> PorMemoria { get; set; } = new();
    public List<LinhaDiscos> PorGeracaoMemoria { get; set; } = new();
    public List<LinhaDiscos> PorIdade { get; set; } = new();
    public List<LinhaDiscos> PorSistemaOperativo { get; set; } = new();
    public List<LinhaDiscos> PorProcessador { get; set; } = new();
    public List<LinhaDiscos> PorAgrupamento { get; set; } = new();

    /// <summary>Perfil médio dos computadores de cada tecnologia de disco (HDD, SSD, NVMe).</summary>
    public List<PerfilDisco> Perfis { get; set; } = new();

    /// <summary>Força da associação (V de Cramér, 0 a 1) entre "ter disco HDD" e cada característica.</summary>
    public List<Associacao> Associacoes { get; set; } = new();

    /// <summary>Pontos para o gráfico de dispersão ano de aquisição × memória RAM.</summary>
    public List<PontoDispersao> Pontos { get; set; } = new();

    public List<EscolaHdd> EscolasHdd { get; set; } = new();
    public List<ComputadorHdd> ComputadoresHdd { get; set; } = new();

    /// <summary>Computadores com SSD/NVMe mas com 4 GB de memória ou menos.</summary>
    public int RapidosComPoucaMemoria { get; set; }

    public int AcoesUpgradeSsd => ComputadoresHdd.Count(c => c.Acao == AcaoRecomendada.UpgradeSsd);
    public int AcoesUpgradeSsdMemoria => ComputadoresHdd.Count(c => c.Acao == AcaoRecomendada.UpgradeSsdMemoria);
    public int AcoesSubstituicao => ComputadoresHdd.Count(c => c.Acao == AcaoRecomendada.Substituicao);
}

/// <summary>Nomes das tecnologias de disco usados nos dados e no relatório.</summary>
public static class TecnologiaDisco
{
    public const string Hdd = "HDD";
    public const string Ssd = "SSD";
    public const string Nvme = "NVMe";
}

public class LinhaDiscos
{
    public string Nome { get; set; } = "";
    public int Hdd { get; set; }
    public int Ssd { get; set; }
    public int Nvme { get; set; }
    public int SemInformacao { get; set; }
    public int Total => Hdd + Ssd + Nvme + SemInformacao;
    public int ComInformacao => Hdd + Ssd + Nvme;
    public double PctHdd => ComInformacao == 0 ? 0 : 100.0 * Hdd / ComInformacao;
}

public class PerfilDisco
{
    public string Tecnologia { get; set; } = "";
    public int Computadores { get; set; }
    public double? IdadeMedia { get; set; }
    public double? MemoriaMedia { get; set; }
    public double PctWindows11 { get; set; }
    public double PctAte4GB { get; set; }
    public double PctGamaEntrada { get; set; }
    public int? CapacidadeMedianaGB { get; set; }
}

public class Associacao
{
    public string Caracteristica { get; set; } = "";
    public double V { get; set; }
    public int Casos { get; set; }
}

public class PontoDispersao
{
    public double Ano { get; set; }
    public int MemoriaGB { get; set; }
    /// <summary>"HDD", "SSD" ou "NVMe".</summary>
    public string Disco { get; set; } = "";
}

public class EscolaHdd
{
    public string Escola { get; set; } = "";
    public string Agrupamento { get; set; } = "";
    public int Hdd { get; set; }
    public int Computadores { get; set; }
}

public enum AcaoRecomendada
{
    /// <summary>Só trocar o HDD por um SSD (o resto do equipamento ainda acompanha).</summary>
    UpgradeSsd,
    /// <summary>Trocar o HDD por SSD e aumentar a memória (4 GB → 8 GB).</summary>
    UpgradeSsdMemoria,
    /// <summary>O upgrade não compensa: equipamento a substituir no próximo plano de renovação.</summary>
    Substituicao
}

public class ComputadorHdd
{
    public string Agrupamento { get; set; } = "";
    public string Escola { get; set; } = "";
    public string Tipo { get; set; } = "";
    public string MarcaModelo { get; set; } = "";
    public string Inventario { get; set; } = "";
    public string NumeroSerie { get; set; } = "";
    public string Processador { get; set; } = "";
    public string Memoria { get; set; } = "";
    public string Disco { get; set; } = "";
    public double? Idade { get; set; }
    public string SistemaOperativo { get; set; } = "";
    public AcaoRecomendada Acao { get; set; }
    public string Motivo { get; set; } = "";
}
