using System.Text.RegularExpressions;
using LeiriaDISIA.Data;
using LeiriaDISIA.Models;
using LeiriaDISIA.Services.RelatorioAnual;
using Microsoft.EntityFrameworkCore;

namespace LeiriaDISIA.Services.RelatorioMensal;

/// <summary>
/// Reúne os números do Relatório Mensal de Atividades (ver <see cref="DadosRelatorioMensal"/>).
/// Só lê a base de dados. A leitura (<see cref="Recolher"/>) está separada da agregação
/// (<see cref="Montar"/>), que trabalha apenas sobre listas já carregadas.
///
/// Regras (as mesmas do resto da aplicação):
///  - intervenções válidas = não canceladas, pelo Ano/Mês da intervenção;
///  - só conta o que aconteceu até ao fim do mês do relatório (ou até hoje, no mês em curso);
///  - categorias somam a quantidade registada em cada intervenção (como no relatório anterior);
///  - tempos de pedidos sem contar o tempo "Em Espera" (mesmas regras dos cartões do módulo Pedidos).
/// </summary>
public class RelatorioMensalColetor
{
    private readonly AppDbContext _db;

    public RelatorioMensalColetor(AppDbContext db) => _db = db;

    /// <summary>Listas de origem para <see cref="Montar"/>.</summary>
    public sealed class Fonte
    {
        public List<Intervencao> Intervencoes { get; set; } = new();
        public List<Escola> Escolas { get; set; } = new();
        public List<Agrupamento> Agrupamentos { get; set; } = new();
        public List<CategoriaIntervencao> Categorias { get; set; } = new();
        public List<PedidoIntervencao> Pedidos { get; set; } = new();
        public List<AtividadeDisia> Atividades { get; set; } = new();
        public List<RelatorioMensalDados> Siga { get; set; } = new();
        public List<IntervencaoEquipamentoNovo> Novos { get; set; } = new();
        public List<EquipamentoRecolhido> Recolhas { get; set; } = new();
        public List<EquipamentoAbatido> Abates { get; set; } = new();
        public int ParqueTotal { get; set; }
    }

    public DadosRelatorioMensal Recolher(int ano, int mes, string autor, string divisao, string telefone, string email)
    {
        var anoAnterior = mes == 1 ? ano - 1 : ano;
        var fonte = new Fonte
        {
            Intervencoes = _db.Intervencoes.AsNoTracking()
                .Include(i => i.Escola)
                .Include(i => i.Agrupamento)
                .Include(i => i.Categorias).ThenInclude(c => c.Categoria)
                .Where(i => (i.Ano == ano || i.Ano == anoAnterior) && i.Estado != EstadoIntervencao.Cancelada)
                .ToList(),
            Escolas = _db.Escolas.AsNoTracking().Where(e => e.Estado != EstadosEscola.Desativada).ToList(),
            Agrupamentos = _db.Agrupamentos.AsNoTracking().OrderBy(a => a.Nome).ToList(),
            Categorias = _db.CategoriasIntervencao.AsNoTracking().ToList(),
            Pedidos = _db.PedidosIntervencao.AsNoTracking()
                .Include(p => p.Escola).ThenInclude(e => e!.Agrupamento)
                .Include(p => p.Agrupamento)
                .ToList(),
            Atividades = _db.AtividadesDisia.AsNoTracking().Include(a => a.Categoria)
                .Where(a => a.Ano == ano || a.Ano == anoAnterior).ToList(),
            Siga = _db.RelatoriosMensaisDados.AsNoTracking().Where(r => r.Ano == ano || r.Ano == anoAnterior).ToList(),
            Novos = _db.IntervencaoEquipamentosNovos.AsNoTracking()
                .Include(n => n.Intervencao)
                .Include(n => n.Equipamento)
                .Where(n => n.Intervencao != null && n.Intervencao.Ano == ano && n.Intervencao.Estado != EstadoIntervencao.Cancelada)
                .ToList(),
            Recolhas = _db.EquipamentosRecolhidos.AsNoTracking().ToList(),
            Abates = _db.EquipamentosAbatidos.AsNoTracking().Where(a => a.DataAbate.Year == ano).ToList(),
            ParqueTotal = _db.Equipamentos.Count(e => e.Estado != EstadosEquipamento.Abatido)
        };

        var dados = Montar(fonte, ano, mes, DateTime.Today);
        dados.Autor = autor;
        dados.Divisao = divisao;
        dados.Telefone = telefone;
        dados.Email = email;
        return dados;
    }

    public static DadosRelatorioMensal Montar(Fonte f, int ano, int mes, DateTime hoje)
    {
        var inicioMes = new DateTime(ano, mes, 1);
        var fimMes = inicioMes.AddMonths(1).AddDays(-1);
        var referencia = fimMes < hoje.Date ? fimMes : hoje.Date;
        if (referencia < inicioMes) referencia = fimMes; // mês futuro: não deve acontecer, mas não parte
        var limite = referencia.AddDays(1);
        var mesAnterior = inicioMes.AddMonths(-1);

        var d = new DadosRelatorioMensal
        {
            Ano = ano,
            Mes = mes,
            DataReferencia = referencia,
            DataGeracao = DateTime.Now,
            TotalEdificios = f.Escolas.Count,
            TotalAgrupamentos = f.Agrupamentos.Count
        };

        bool Valida(Intervencao i) => i.Estado != EstadoIntervencao.Cancelada && i.Data < limite;
        var doMes = f.Intervencoes.Where(i => i.Ano == ano && i.Mes == mes && Valida(i)).ToList();
        var doAno = f.Intervencoes.Where(i => i.Ano == ano && i.Mes >= 1 && i.Mes <= mes && Valida(i)).ToList();
        var doMesAnterior = f.Intervencoes.Where(i => i.Ano == mesAnterior.Year && i.Mes == mesAnterior.Month && i.Estado != EstadoIntervencao.Cancelada).ToList();

        // ---------------- Intervenções do mês ----------------
        d.Intervencoes = doMes.Count;
        d.IntervencoesFechadas = doMes.Count(i => i.Estado == EstadoIntervencao.Fechada);
        d.EscolasApoiadas = doMes.Select(i => i.EscolaId).Distinct().Count();
        d.AgrupamentosEnvolvidos = doMes.Where(i => i.AgrupamentoId != null).Select(i => i.AgrupamentoId).Distinct().Count();
        d.AreasIntervencionadas = doMes.Sum(i => i.Categorias.Count(c => c.Categoria != null));
        d.ComPedidoOrigem = doMes.Count(i => i.PedidoOrigemId != null);

        var (deslocacoes, km, dias) = Logistica(doMes);
        d.Deslocacoes = deslocacoes;
        d.KmEstimados = km;
        d.DiasNoTerreno = dias;

        var diasNoMes = DateTime.DaysInMonth(ano, mes);
        d.IntervencoesPorDia = new int[diasNoMes];
        foreach (var i in doMes.Where(i => i.Data.Year == ano && i.Data.Month == mes)) d.IntervencoesPorDia[i.Data.Day - 1]++;
        foreach (var i in doMes)
            if (i.Data.DayOfWeek is >= DayOfWeek.Monday and <= DayOfWeek.Friday)
                d.PorDiaSemana[(int)i.Data.DayOfWeek - 1]++;

        // Categorias (cores da aplicação) — soma das quantidades, como no relatório anterior.
        string CorCategoria(string nome) =>
            f.Categorias.FirstOrDefault(c => string.Equals(c.Nome, nome, StringComparison.OrdinalIgnoreCase))?.CorHex is { Length: > 0 } cor
                ? cor : "#1F4E79";
        List<ItemValorCor> Categorias(IEnumerable<Intervencao> lista) => lista
            .SelectMany(i => i.Categorias)
            .Where(c => c.Categoria != null)
            .GroupBy(c => c.Categoria!.Nome)
            .Select(g => new ItemValorCor(g.Key, g.Sum(x => Math.Max(1, x.Quantidade)), CorCategoria(g.Key)))
            .OrderByDescending(c => c.Valor).ThenBy(c => c.Nome)
            .ToList();
        d.Categorias = Categorias(doMes);

        // Agrupamentos (todos, mesmo a zero: o PDF decide o que mostrar)
        AgrupamentoMes Agrupamento(string nome, string abreviatura, List<Intervencao> lista, int escolasNoAgrupamento) => new()
        {
            Nome = nome,
            Abreviatura = abreviatura,
            Total = lista.Count,
            Fechadas = lista.Count(i => i.Estado == EstadoIntervencao.Fechada),
            Pendentes = lista.Count(i => i.Estado == EstadoIntervencao.Pendente),
            EmProgresso = lista.Count(i => i.Estado == EstadoIntervencao.EmProgresso),
            EmEspera = lista.Count(i => i.Estado == EstadoIntervencao.EmEspera),
            EscolasApoiadas = lista.Select(i => i.EscolaId).Distinct().Count(),
            EscolasNoAgrupamento = escolasNoAgrupamento,
            PorCategoria = d.Categorias.Select(cat => lista.Count(i => i.Categorias.Any(c => c.Categoria?.Nome == cat.Nome))).ToArray()
        };
        d.Agrupamentos = f.Agrupamentos
            .Select(a => Agrupamento(a.Nome, Abreviatura(a), doMes.Where(i => i.AgrupamentoId == a.Id).ToList(),
                f.Escolas.Count(e => e.AgrupamentoId == a.Id)))
            .ToList();
        var semAgrupamento = doMes.Where(i => i.AgrupamentoId == null).ToList();
        if (semAgrupamento.Count > 0)
            d.Agrupamentos.Add(Agrupamento("(Sem agrupamento)", "S/A", semAgrupamento, 0));
        d.Agrupamentos = d.Agrupamentos.OrderByDescending(a => a.Total).ThenBy(a => a.Abreviatura).ToList();

        d.EscolasDoMes = EscolasOrdenadas(doMes);

        // Pontos do mapa
        var porEscolaMes = doMes.GroupBy(i => i.EscolaId).ToDictionary(g => g.Key, g => g.Count());
        var porEscolaAno = doAno.GroupBy(i => i.EscolaId).ToDictionary(g => g.Key, g => g.Count());
        d.Pontos = f.Escolas
            .Where(e => e.Latitude is { } lat && e.Longitude is { } lon && lat is > 36 and < 43 && lon is > -10 and < -6)
            .Select(e => new PontoEscola
            {
                Nome = LimparNome(e.Nome),
                Latitude = e.Latitude!.Value,
                Longitude = e.Longitude!.Value,
                IntervencoesMes = porEscolaMes.GetValueOrDefault(e.Id),
                IntervencoesAno = porEscolaAno.GetValueOrDefault(e.Id)
            })
            .ToList();

        // ---------------- Comparação ----------------
        d.IntervencoesMesAnterior = doMesAnterior.Count;
        d.EscolasMesAnterior = doMesAnterior.Select(i => i.EscolaId).Distinct().Count();
        d.MediaMensalIntervencoes = doAno.Count / (double)mes;

        // ---------------- Pedidos ----------------
        bool NoMes(DateTime data, DateTime mesRef) => data.Year == mesRef.Year && data.Month == mesRef.Month;
        var pedidos = f.Pedidos.Where(p => p.DataPedido.Date <= referencia).ToList();
        var pedidosDoMes = pedidos.Where(p => NoMes(p.DataPedido, inicioMes)).ToList();
        d.PedidosRecebidos = pedidosDoMes.Count;
        d.PedidosDoMesCancelados = pedidosDoMes.Count(p => p.Estado == EstadoPedido.Cancelado);
        d.PedidosConcluidosNoMes = f.Pedidos.Count(p => p.Estado == EstadoPedido.Concluido && p.DataConclusao is { } dc && NoMes(dc, inicioMes) && dc.Date <= referencia);
        // "Em aberto" à data de referência: ainda em aberto hoje, ou concluído só depois dessa data.
        bool EmAbertoNaReferencia(PedidoIntervencao p) =>
            p.EstaEmAberto || (p.Estado == EstadoPedido.Concluido && p.DataConclusao is { } dc && dc.Date > referencia);
        d.PedidosDoMesEmAberto = pedidosDoMes.Count(EmAbertoNaReferencia);
        d.PedidosEmAbertoFimMes = pedidos.Count(EmAbertoNaReferencia);
        d.PedidosMesAnterior = f.Pedidos.Count(p => NoMes(p.DataPedido, mesAnterior));

        double? Media(IEnumerable<PedidoIntervencao> lista)
        {
            var diasConclusao = lista.Select(p => p.DiasParaConclusaoExcluindoEspera).Where(x => x != null).Select(x => Math.Max(0, x!.Value)).ToList();
            return diasConclusao.Count == 0 ? null : diasConclusao.Average();
        }
        var concluidos = f.Pedidos.Where(p => p.Estado == EstadoPedido.Concluido && p.DataConclusao != null && p.DataConclusao.Value.Date <= referencia).ToList();
        d.TempoMedioMes = Media(concluidos.Where(p => NoMes(p.DataPedido, inicioMes)));
        d.TempoMedioMesAnterior = Media(concluidos.Where(p => NoMes(p.DataPedido, mesAnterior)));
        d.TempoMedioAno = Media(concluidos.Where(p => p.DataConclusao!.Value.Year == ano));
        var temposMes = concluidos.Where(p => NoMes(p.DataConclusao!.Value, inicioMes))
            .Select(p => p.DiasParaConclusaoExcluindoEspera).Where(x => x != null).Select(x => Math.Max(0, x!.Value)).ToList();
        if (temposMes.Count > 0)
            d.TemposConclusaoMes = new List<ItemValor>
            {
                new("Mesmo dia", temposMes.Count(x => x == 0)),
                new("1 a 3 dias", temposMes.Count(x => x is >= 1 and <= 3)),
                new("4 a 7 dias", temposMes.Count(x => x is >= 4 and <= 7)),
                new("8 a 14 dias", temposMes.Count(x => x is >= 8 and <= 14)),
                new("Mais de 14 dias", temposMes.Count(x => x > 14)),
            };
        foreach (var p in pedidos.Where(p => p.DataPedido.Year == ano && p.DataPedido.Month <= mes))
            d.PedidosRecebidosPorMes[p.DataPedido.Month - 1]++;
        foreach (var p in concluidos.Where(p => p.DataConclusao!.Value.Year == ano && p.DataConclusao.Value.Month <= mes))
            d.PedidosConcluidosPorMes[p.DataConclusao!.Value.Month - 1]++;
        d.PedidosAno = d.PedidosRecebidosPorMes.Sum();
        d.ResumoPedidos = LeiriaDISIA.Services.RelatorioPedidos.RelatorioPedidosColetor.Montar(f.Pedidos, ano, mes, hoje);
        d.PedidosConcluidosAno = d.PedidosConcluidosPorMes.Sum();

        // ---------------- Equipamento ----------------
        var novosMes = f.Novos.Where(n => n.Intervencao != null && n.Intervencao.Ano == ano && n.Intervencao.Mes == mes
                                          && n.Intervencao.Data < limite).ToList();
        d.NovosEntregues = novosMes.Count;
        d.EscolasComNovos = novosMes.Select(n => n.Intervencao!.EscolaId).Distinct().Count();
        d.NovosPorTipo = novosMes.GroupBy(n => NormalizarTipo(n.Equipamento?.Tipo))
            .Select(g => new ItemValor(g.Key, g.Count())).OrderByDescending(x => x.Valor).ToList();
        d.NovosEntreguesAno = f.Novos.Count(n => n.Intervencao != null && n.Intervencao.Ano == ano && n.Intervencao.Mes <= mes && n.Intervencao.Data < limite);
        d.Recolhas = f.Recolhas.Count(r => NoMes(r.DataRecolha, inicioMes) && r.DataRecolha < limite);
        d.EntreguesNoMes = f.Recolhas.Count(r => r.DataEntrega is { } de && NoMes(de, inicioMes) && de < limite && r.EstaEntregue);
        d.AbatesNoMes = f.Abates.Count(a => NoMes(a.DataAbate, inicioMes) && a.DataAbate < limite);
        d.PendentesReparacao = f.Recolhas.Count(r => r.DataRecolha < limite && (r.DataEntrega == null || r.DataEntrega >= limite));
        d.ParqueTotal = f.ParqueTotal;

        // ---------------- SIGA ----------------
        var sigaMes = f.Siga.FirstOrDefault(s => s.Ano == ano && s.Mes == mes);
        if (sigaMes != null)
        {
            d.SigaTipificacao = sigaMes.TotalAlteracaoTipificacao;
            d.SigaEstado = sigaMes.TotalEstadoTickets;
            d.SigaPasswords = sigaMes.TotalAlteracaoPasswords;
            d.SigaUtilizadores = sigaMes.TotalUtilizadoresCriados;
            d.TextoBalanco = sigaMes.TextoBalancoGeral;
            d.TextoDesafios = sigaMes.TextoDesafios;
            d.TextoPropostas = sigaMes.TextoPropostas;
            d.TextoNotaFinal = sigaMes.TextoNotaFinal;
        }
        d.SigaPorMes = f.Siga.Where(s => s.Ano == ano && s.Mes >= 1 && s.Mes <= mes)
            .OrderBy(s => s.Mes)
            .Select(s => new DadosSigaMes
            {
                Mes = s.Mes,
                Tipificacao = s.TotalAlteracaoTipificacao,
                EstadoTickets = s.TotalEstadoTickets,
                Passwords = s.TotalAlteracaoPasswords,
                Utilizadores = s.TotalUtilizadoresCriados
            })
            .ToList();
        var sigaAnterior = f.Siga.FirstOrDefault(s => s.Ano == mesAnterior.Year && s.Mes == mesAnterior.Month);
        d.SigaMesAnterior = sigaAnterior == null ? 0
            : sigaAnterior.TotalAlteracaoTipificacao + sigaAnterior.TotalEstadoTickets + sigaAnterior.TotalAlteracaoPasswords + sigaAnterior.TotalUtilizadoresCriados;

        // ---------------- Atividades DISIA ----------------
        var atividadesMes = f.Atividades.Where(a => a.Ano == ano && a.Mes == mes).OrderBy(a => a.Data).ToList();
        d.Atividades = atividadesMes.Select(a => new AtividadeMes
        {
            Data = a.Data,
            Categoria = a.Categoria?.Nome ?? "Outros",
            Cor = a.Categoria?.CorHex is { Length: > 0 } cor ? cor : "#64748B",
            Local = a.Local?.Trim() ?? "",
            Descricao = a.Descricao?.Trim() ?? "",
            Quantidade = Math.Max(1, a.Quantidade),
            Estado = a.Estado switch
            {
                EstadoIntervencao.Fechada => "Concluída",
                EstadoIntervencao.Pendente => "Pendente",
                EstadoIntervencao.EmProgresso => "Em progresso",
                EstadoIntervencao.EmEspera => "Em espera",
                _ => a.Estado.ToString()
            }
        }).ToList();
        d.DisiaPorCategoria = d.Atividades.GroupBy(a => a.Categoria)
            .Select(g => new ItemValorCor(g.Key, g.Sum(a => a.Quantidade), g.First().Cor))
            .OrderByDescending(c => c.Valor).ToList();
        d.DisiaPorDia = new int[diasNoMes];
        foreach (var a in atividadesMes.Where(a => a.Data.Year == ano && a.Data.Month == mes)) d.DisiaPorDia[a.Data.Day - 1]++;
        d.DisiaMesAnterior = f.Atividades.Where(a => a.Ano == mesAnterior.Year && a.Mes == mesAnterior.Month).Sum(a => Math.Max(1, a.Quantidade));

        // ---------------- Ano ----------------
        foreach (var i in doAno) d.IntervencoesPorMesAno[i.Mes - 1]++;
        for (var m = 1; m <= mes; m++)
            d.EscolasPorMesAno[m - 1] = doAno.Where(i => i.Mes == m).Select(i => i.EscolaId).Distinct().Count();
        foreach (var a in f.Atividades.Where(a => a.Ano == ano && a.Mes >= 1 && a.Mes <= mes))
            d.DisiaPorMesAno[a.Mes - 1] += Math.Max(1, a.Quantidade);
        d.IntervencoesAno = doAno.Count;
        d.EscolasApoiadasAno = doAno.Select(i => i.EscolaId).Distinct().Count();
        d.DisiaAno = d.DisiaPorMesAno.Sum();
        var (_, kmAno, diasAno) = Logistica(doAno);
        d.KmEstimadosAno = kmAno;
        d.DiasNoTerrenoAno = diasAno;
        d.CategoriasAno = Categorias(doAno);
        d.AgrupamentosAno = f.Agrupamentos
            .Select(a =>
            {
                var r = new AgrupamentoAno { Nome = a.Nome, Abreviatura = Abreviatura(a) };
                foreach (var i in doAno.Where(i => i.AgrupamentoId == a.Id)) r.PorMes[i.Mes - 1]++;
                return r;
            })
            .Where(a => a.Total > 0)
            .OrderByDescending(a => a.Total)
            .ToList();
        d.TopEscolasAno = EscolasOrdenadas(doAno).Take(5).ToList();
        var maiorDia = doAno.GroupBy(i => i.Data.Date).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).FirstOrDefault();
        if (maiorDia != null)
        {
            d.DiaComMaisIntervencoes = maiorDia.Key;
            d.MaximoIntervencoesNumDia = maiorDia.Count();
        }

        return d;
    }

    // =========================================================================================

    private static (int Deslocacoes, double Km, int Dias) Logistica(IEnumerable<Intervencao> lista)
    {
        var deslocacoes = lista
            .Select(i => (Dia: i.Data.Date, i.EscolaId, Km: i.Escola?.DistanciaKmSede))
            .DistinctBy(x => (x.Dia, x.EscolaId))
            .ToList();
        return (deslocacoes.Count,
                deslocacoes.Where(x => x.Km is > 0).Sum(x => 2 * x.Km!.Value),
                deslocacoes.Select(x => x.Dia).Distinct().Count());
    }

    private static List<EscolaMes> EscolasOrdenadas(IEnumerable<Intervencao> lista) => lista
        .GroupBy(i => i.EscolaId)
        .Select(g => new EscolaMes
        {
            Nome = LimparNome(g.First().Escola?.Nome),
            Agrupamento = g.First().Agrupamento is { } a ? Abreviatura(a) : "—",
            Intervencoes = g.Count(),
            Areas = string.Join(", ", g.SelectMany(i => i.Categorias).Where(c => c.Categoria != null)
                .GroupBy(c => c.Categoria!.Nome).OrderByDescending(x => x.Count()).Select(x => x.Key).Take(3)),
            UltimaIntervencao = g.Max(i => i.Data)
        })
        .OrderByDescending(e => e.Intervencoes).ThenBy(e => e.Nome)
        .ToList();

    private static string Abreviatura(Agrupamento a) => string.IsNullOrWhiteSpace(a.Abreviatura) ? a.Nome : a.Abreviatura!.Trim();

    private static string LimparNome(string? nome) =>
        string.IsNullOrWhiteSpace(nome) ? "—" : Regex.Replace(nome.Trim(), @"\s+", " ").TrimEnd(',', '.', ';');

    private static string NormalizarTipo(string? tipo)
    {
        if (string.IsNullOrWhiteSpace(tipo)) return "Sem tipo";
        var t = tipo.Trim();
        return char.ToUpper(t[0]) + t[1..];
    }
}
