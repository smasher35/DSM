namespace LeiriaDISIA.Services.RelatorioAnual;

// =============================================================================================
// Dados do Relatório Anual de Atividades (PDF).
//
// Objeto "plano" (sem Entity Framework nem WPF): é preenchido por RelatorioAnualColetor a partir
// da base de dados e depois entregue ao RelatorioAnualPdf, que só desenha. Esta separação permite
// que toda a composição do PDF (textos, análises e gráficos) dependa apenas destes números — fica
// mais simples de manter e pode ser testada sem a aplicação aberta.
//
// Convenção: todos os arrays "PorMes" têm 12 posições (índice 0 = janeiro).
// =============================================================================================

public class RelatorioAnualDados
{
    public int Ano { get; set; }
    public string Autor { get; set; } = "";
    public string Divisao { get; set; } = "";
    public string Telefone { get; set; } = "";
    public string Email { get; set; } = "";
    public DateTime DataGeracao { get; set; } = DateTime.Now;

    /// <summary>Versão "Escolas" do relatório (para enviar à Divisão de Educação): só o trabalho
    /// realizado nas e para as escolas — sem o capítulo das Atividades da DISIA nem as referências
    /// a essas atividades na capa, no sumário e nas conclusões. Os restantes capítulos são iguais.</summary>
    public bool ApenasEscolas { get; set; }

    /// <summary>Mostra, no capítulo do parque informático (e nas referências ao inventário no
    /// sumário e nas conclusões), um aviso bem visível de que o inventário ainda não está completo
    /// — está a ser feito à medida que se realizam as intervenções nas escolas. Escolhido na janela
    /// Relatórios (ligado por omissão enquanto o inventário estiver em curso).</summary>
    public bool InventarioEmCurso { get; set; } = true;

    /// <summary>Os mesmos números para o ano anterior, calculados a partir dos registos da
    /// aplicação (ver RelatorioAnualColetor) — dão origem ao capítulo "Comparação com o Ano
    /// Anterior". Null quando não há intervenções registadas nesse ano (ex.: o primeiro ano de
    /// utilização da aplicação): o capítulo não aparece.</summary>
    public RelatorioAnualDados? AnoAnterior { get; set; }

    /// <summary>Último mês do ano com dados (para o ano em curso, evita tratar como "zero" os meses
    /// que ainda não aconteceram — ex.: médias mensais e comparações).</summary>
    public int UltimoMesComDados { get; set; } = 12;

    public DadosEscolas Escolas { get; set; } = new();
    public DadosIntervencoes Intervencoes { get; set; } = new();
    public List<DadosAgrupamento> Agrupamentos { get; set; } = new();
    public List<DadosCategoria> Categorias { get; set; } = new();
    public List<DadosEscolaTop> TopEscolas { get; set; } = new();
    public DadosPedidos Pedidos { get; set; } = new();
    public DadosEquipamento Equipamento { get; set; } = new();
    public DadosAtividadesDisia AtividadesDisia { get; set; } = new();
    public DadosSiga Siga { get; set; } = new();
    public DadosLogistica Logistica { get; set; } = new();
}

public class DadosEscolas
{
    /// <summary>Escolas/JI não desativadas.</summary>
    public int TotalAtivas { get; set; }
    /// <summary>Escolas/JI distintas com pelo menos uma intervenção válida no ano.</summary>
    public int Intervencionadas { get; set; }
    public List<DadosTipoEstabelecimento> PorTipo { get; set; } = new();
    /// <summary>Quantas escolas tiveram 1, 2–3, 4–5, 6–9 e 10 ou mais intervenções no ano.</summary>
    public List<ItemValor> DistribuicaoPorEscola { get; set; } = new();
}

public class DadosTipoEstabelecimento
{
    public string Tipo { get; set; } = "";
    public int Total { get; set; }
    public int Intervencionadas { get; set; }
    public int Intervencoes { get; set; }
}

public class DadosIntervencoes
{
    /// <summary>Intervenções válidas (não canceladas) no ano.</summary>
    public int Total { get; set; }
    /// <summary>Intervenções válidas no ano anterior, ou null se não houver registos desse ano
    /// (a aplicação só começou a ser usada este ano) — nesse caso não se mostra comparação.</summary>
    public int? TotalAnoAnterior { get; set; }
    public int[] PorMes { get; set; } = new int[12];
    public int[]? PorMesAnoAnterior { get; set; }
    /// <summary>Segunda a sexta (índice 0 = segunda); fins de semana somados em <see cref="FimDeSemana"/>.</summary>
    public int[] PorDiaSemana { get; set; } = new int[5];
    public int FimDeSemana { get; set; }
    public int Fechadas { get; set; }
    public int Pendentes { get; set; }
    public int EmProgresso { get; set; }
    public int EmEspera { get; set; }
    /// <summary>Intervenções que nasceram de um Pedido de Intervenção registado.</summary>
    public int ComPedidoOrigem { get; set; }
    /// <summary>Intervenções com Nº de suporte SIGA associado.</summary>
    public int ComSuporteSiga { get; set; }
    /// <summary>Total de "áreas" intervencionadas (soma das categorias de todas as intervenções —
    /// uma deslocação pode envolver várias áreas).</summary>
    public int TotalAreasIntervencionadas { get; set; }
}

public class DadosAgrupamento
{
    public string Nome { get; set; } = "";
    public string Abreviatura { get; set; } = "";
    public int Intervencoes { get; set; }
    public int EscolasNoAgrupamento { get; set; }
    public int EscolasIntervencionadas { get; set; }
    public int[] PorMes { get; set; } = new int[12];
    /// <summary>Nº de intervenções por categoria, pela mesma ordem de <see cref="RelatorioAnualDados.Categorias"/>.</summary>
    public int[] PorCategoria { get; set; } = Array.Empty<int>();
}

public class DadosCategoria
{
    public string Nome { get; set; } = "";
    public string CorHex { get; set; } = "#1F4E79";
    /// <summary>Nº de intervenções que envolveram esta categoria.</summary>
    public int Total { get; set; }
    public int[] PorMes { get; set; } = new int[12];
}

public class DadosEscolaTop
{
    public string Nome { get; set; } = "";
    public string Agrupamento { get; set; } = "";
    public string Tipo { get; set; } = "";
    public int Intervencoes { get; set; }
    public string CategoriaPrincipal { get; set; } = "";
    public DateTime? UltimaIntervencao { get; set; }
}

public class DadosPedidos
{
    /// <summary>Pedidos recebidos (data do pedido) no ano.</summary>
    public int Recebidos { get; set; }
    /// <summary>Dos recebidos no ano: quantos estão concluídos.</summary>
    public int Concluidos { get; set; }
    public int EmAberto { get; set; }
    public int Cancelados { get; set; }
    public int[] RecebidosPorMes { get; set; } = new int[12];
    /// <summary>Pedidos concluídos (data de conclusão) em cada mês do ano.</summary>
    public int[] ConcluidosPorMes { get; set; } = new int[12];
    /// <summary>Tempo médio de conclusão, em dias, excluindo o tempo "Em Espera" (mesma regra dos
    /// cartões do módulo Pedidos). Null se não houver pedidos concluídos.</summary>
    public double? TempoMedioDias { get; set; }
    public double? TempoMedianoDias { get; set; }
    /// <summary>Distribuição dos tempos de conclusão por faixas (ex.: "Mesmo dia", "1–3 dias"...).</summary>
    public List<ItemValor> DistribuicaoTempos { get; set; } = new();
    /// <summary>% de pedidos concluídos em 7 dias ou menos.</summary>
    public double? PercentagemAte7Dias { get; set; }
    public int EmAbertoHaMaisDe21Dias { get; set; }
}

public class DadosEquipamento
{
    /// <summary>Equipamento em uso (exclui abatidos).</summary>
    public int TotalParque { get; set; }
    public List<ItemValor> PorTipo { get; set; } = new();
    /// <summary>Idade do parque por faixas de ano de aquisição.</summary>
    public List<ItemValor> IdadeFaixas { get; set; } = new();
    public int SemDataAquisicao { get; set; }
    /// <summary>Computadores (secretária, portáteis, mini PC, servidores) em uso.</summary>
    public int Computadores { get; set; }
    public List<ItemValor> SistemasOperativos { get; set; } = new();
    public int ComputadoresWindows10 { get; set; }
    public int ComputadoresWindows11 { get; set; }
    public int ObsolescenciaAtual { get; set; }
    public int ObsolescenciaAMonitorizar { get; set; }
    public int ObsolescenciaObsoleto { get; set; }
    public int ObsolescenciaSemDados { get; set; }

    /// <summary>Equipamento novo entregue às escolas no ano (via Intervenções).</summary>
    public int NovosEntregues { get; set; }
    public int EscolasComEquipamentoNovo { get; set; }
    public List<ItemValor> NovosPorTipo { get; set; } = new();

    public int Recolhas { get; set; }
    public int RecolhasEntregues { get; set; }
    public int RecolhasAbatidas { get; set; }
    public int RecolhasPendentes { get; set; }
    /// <summary>Tempo médio, em dias, entre a recolha e a devolução à escola.</summary>
    public double? TempoMedioReparacaoDias { get; set; }
    public int[] RecolhasPorMes { get; set; } = new int[12];
    public int Abates { get; set; }
}

public class DadosAtividadesDisia
{
    /// <summary>Total de atividades (soma das quantidades).</summary>
    public int Total { get; set; }
    public int Registos { get; set; }
    public int Concluidas { get; set; }
    public List<ItemValorCor> PorCategoria { get; set; } = new();
    public int[] PorMes { get; set; } = new int[12];
}

public class DadosSiga
{
    public List<DadosSigaMes> Meses { get; set; } = new();
    public int TotalTipificacao => Meses.Sum(m => m.Tipificacao);
    public int TotalEstadoTickets => Meses.Sum(m => m.EstadoTickets);
    public int TotalPasswords => Meses.Sum(m => m.Passwords);
    public int TotalUtilizadores => Meses.Sum(m => m.Utilizadores);
    public int TotalOperacoes => TotalTipificacao + TotalEstadoTickets + TotalPasswords + TotalUtilizadores;
}

public class DadosSigaMes
{
    public int Mes { get; set; }
    public int Tipificacao { get; set; }
    public int EstadoTickets { get; set; }
    public int Passwords { get; set; }
    public int Utilizadores { get; set; }
    public int Total => Tipificacao + EstadoTickets + Passwords + Utilizadores;
}

public class DadosLogistica
{
    /// <summary>Distância média (km) das escolas/JI à sede da DISIA, das que têm distância calculada.</summary>
    public double? DistanciaMediaKm { get; set; }
    public string? EscolaMaisDistante { get; set; }
    public double? EscolaMaisDistanteKm { get; set; }
    /// <summary>Deslocações distintas (mesma escola no mesmo dia conta como uma).</summary>
    public int Deslocacoes { get; set; }
    /// <summary>Estimativa de km percorridos: ida e volta à sede por cada deslocação, para as
    /// escolas com distância calculada (não inclui deslocações encadeadas entre escolas).</summary>
    public double KmEstimados { get; set; }
    public int DeslocacoesComDistancia { get; set; }
    public int DiasComIntervencoes { get; set; }
}

public class ItemValor
{
    public string Nome { get; set; } = "";
    public int Valor { get; set; }

    public ItemValor() { }
    public ItemValor(string nome, int valor) { Nome = nome; Valor = valor; }
}

public class ItemValorCor : ItemValor
{
    public string CorHex { get; set; } = "#1F4E79";

    public ItemValorCor() { }
    public ItemValorCor(string nome, int valor, string corHex) : base(nome, valor) { CorHex = corHex; }
}
