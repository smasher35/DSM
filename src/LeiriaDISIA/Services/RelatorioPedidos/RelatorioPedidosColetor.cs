using System.Text.RegularExpressions;
using LeiriaDISIA.Data;
using LeiriaDISIA.Models;
using LeiriaDISIA.Services.RelatorioAnual;
using Microsoft.EntityFrameworkCore;

namespace LeiriaDISIA.Services.RelatorioPedidos;

/// <summary>
/// Reúne os números do relatório mensal de Pedidos de Intervenção (ver <see cref="DadosRelatorioPedidos"/>).
/// Mesmas regras dos cartões do módulo Pedidos:
///  - tempo de conclusão sem contar o tempo «Em Espera» (PedidoIntervencao.DiasParaConclusaoExcluindoEspera);
///  - tempo médio do mês = pedidos FEITOS no mês e já concluídos; do ano = concluídos no ano até ao fim do mês;
///  - concluídos no mês = pela data de conclusão (podem ter sido feitos em meses anteriores).
/// «Em aberto» numa data = pedido já feito nessa data e que ainda está em aberto, ou que só foi
/// concluído depois dela (os cancelados não contam, por não terem data de cancelamento).
/// </summary>
public class RelatorioPedidosColetor
{
    private readonly AppDbContext _db;

    public RelatorioPedidosColetor(AppDbContext db) => _db = db;

    public DadosRelatorioPedidos Recolher(int ano, int mes, string autor, string divisao, string telefone, string email)
    {
        var pedidos = _db.PedidosIntervencao.AsNoTracking()
            .Include(p => p.Escola).ThenInclude(e => e!.Agrupamento)
            .Include(p => p.Agrupamento)
            .ToList();
        var d = Montar(pedidos, ano, mes, DateTime.Today);
        d.Autor = autor;
        d.Divisao = divisao;
        d.Telefone = telefone;
        d.Email = email;
        return d;
    }

    public static string NomeEstado(EstadoPedido estado) => estado switch
    {
        EstadoPedido.Concluido => "Concluído",
        EstadoPedido.EmAndamento => "Em andamento",
        EstadoPedido.EmEspera => "Em espera",
        EstadoPedido.Pendente => "Pendente",
        EstadoPedido.Cancelado => "Cancelado",
        _ => estado.ToString()
    };

    public static string CorEstado(EstadoPedido estado) => estado switch
    {
        EstadoPedido.Concluido => "#16A34A",
        EstadoPedido.EmAndamento => "#2E75B6",
        EstadoPedido.EmEspera => "#F59E0B",
        EstadoPedido.Pendente => "#DC2626",
        _ => "#94A3B8"
    };

    public static DadosRelatorioPedidos Montar(IReadOnlyList<PedidoIntervencao> todos, int ano, int mes, DateTime hoje)
    {
        var inicioMes = new DateTime(ano, mes, 1);
        var fimMes = inicioMes.AddMonths(1).AddDays(-1);
        var referencia = fimMes < hoje.Date ? fimMes : hoje.Date;
        if (referencia < inicioMes) referencia = fimMes;
        var mesAnterior = inicioMes.AddMonths(-1);

        bool NoMes(DateTime data, DateTime mesRef) => data.Year == mesRef.Year && data.Month == mesRef.Month;
        bool EmAbertoEm(PedidoIntervencao p, DateTime data) =>
            p.DataPedido.Date <= data &&
            (p.EstaEmAberto || (p.Estado == EstadoPedido.Concluido && p.DataConclusao is { } dc && dc.Date > data));
        bool ConcluidoAte(PedidoIntervencao p, DateTime data) =>
            p.Estado == EstadoPedido.Concluido && p.DataConclusao is { } dc && dc.Date <= data;

        var d = new DadosRelatorioPedidos { Ano = ano, Mes = mes, DataReferencia = referencia, DataGeracao = DateTime.Now };

        var doMes = todos.Where(p => NoMes(p.DataPedido, inicioMes) && p.DataPedido.Date <= referencia).ToList();
        var concluidosNoMes = todos.Where(p => ConcluidoAte(p, referencia) && NoMes(p.DataConclusao!.Value, inicioMes))
            .OrderBy(p => p.DataConclusao).ToList();

        d.EmAbertoInicio = todos.Count(p => EmAbertoEm(p, inicioMes.AddDays(-1)));
        d.Recebidos = doMes.Count;
        d.ConcluidosNoMes = concluidosNoMes.Count;
        d.ConcluidosDeMesesAnteriores = concluidosNoMes.Count(p => p.DataPedido.Date < inicioMes);
        d.CanceladosDoMes = doMes.Count(p => p.Estado == EstadoPedido.Cancelado);
        var abertosFim = todos.Where(p => EmAbertoEm(p, referencia)).OrderBy(p => p.DataPedido).ToList();
        d.EmAbertoFim = abertosFim.Count;
        d.DoMesConcluidos = doMes.Count(p => ConcluidoAte(p, referencia));
        d.DoMesEmAberto = doMes.Count(p => EmAbertoEm(p, referencia));
        d.RecebidosMesAnterior = todos.Count(p => NoMes(p.DataPedido, mesAnterior));
        d.ComNumeroSiga = doMes.Count(p => !string.IsNullOrWhiteSpace(p.NumeroSuporteSiga));
        var doAno = todos.Where(p => p.DataPedido.Year == ano && p.DataPedido.Date <= referencia).ToList();
        d.RecebidosAno = doAno.Count;
        d.ComNumeroSigaAno = doAno.Count(p => !string.IsNullOrWhiteSpace(p.NumeroSuporteSiga));
        d.ConcluidosAno = todos.Count(p => ConcluidoAte(p, referencia) && p.DataConclusao!.Value.Year == ano);

        // Estado dos pedidos do mês, à data de referência
        EstadoPedido EstadoNaReferencia(PedidoIntervencao p) =>
            ConcluidoAte(p, referencia) ? EstadoPedido.Concluido
            : p.Estado == EstadoPedido.Concluido ? EstadoPedido.EmAndamento // concluído só depois: estava em curso
            : p.Estado;
        var ordemEstados = new[] { EstadoPedido.Concluido, EstadoPedido.EmAndamento, EstadoPedido.EmEspera, EstadoPedido.Pendente, EstadoPedido.Cancelado };
        d.EstadoPedidosDoMes = ordemEstados
            .Select(e => new ItemValorCor(NomeEstado(e), doMes.Count(p => EstadoNaReferencia(p) == e), CorEstado(e)))
            .Where(x => x.Valor > 0).ToList();
        d.EmAbertoPorEstado = ordemEstados.Skip(1).Take(3)
            .Select(e => new ItemValorCor(NomeEstado(e), abertosFim.Count(p => EstadoNaReferencia(p) == e), CorEstado(e)))
            .Where(x => x.Valor > 0).ToList();
        int DiasAberto(PedidoIntervencao p) => Math.Max(0, (referencia - p.DataPedido.Date).Days);
        d.EmAbertoPorIdade = new List<ItemValor>
        {
            new("Até 7 dias", abertosFim.Count(p => DiasAberto(p) <= 7)),
            new("8 a 21 dias", abertosFim.Count(p => DiasAberto(p) is >= 8 and <= 21)),
            new("22 a 60 dias", abertosFim.Count(p => DiasAberto(p) is >= 22 and <= 60)),
            new("Mais de 60 dias", abertosFim.Count(p => DiasAberto(p) > 60)),
        };

        // ---- Tempos ----
        static List<int> Tempos(IEnumerable<PedidoIntervencao> lista) => lista
            .Select(p => p.DiasParaConclusaoExcluindoEspera).Where(x => x != null).Select(x => Math.Max(0, x!.Value)).ToList();
        static double? Media(List<int> t) => t.Count == 0 ? null : t.Average();
        var concluidosAteRef = todos.Where(p => ConcluidoAte(p, referencia)).ToList();
        d.TempoMedioMes = Media(Tempos(concluidosAteRef.Where(p => NoMes(p.DataPedido, inicioMes))));
        d.TempoMedioMesAnterior = Media(Tempos(concluidosAteRef.Where(p => NoMes(p.DataPedido, mesAnterior))));
        d.TempoMedioAno = Media(Tempos(concluidosAteRef.Where(p => p.DataConclusao!.Value.Year == ano)));
        var temposNoMes = Tempos(concluidosNoMes).OrderBy(x => x).ToList();
        if (temposNoMes.Count > 0)
        {
            d.TempoMedioConcluidosNoMes = temposNoMes.Average();
            d.TempoMedianoConcluidosNoMes = temposNoMes.Count % 2 == 1
                ? temposNoMes[temposNoMes.Count / 2]
                : (temposNoMes[temposNoMes.Count / 2 - 1] + temposNoMes[temposNoMes.Count / 2]) / 2.0;
            d.PctAte7Dias = 100.0 * temposNoMes.Count(x => x <= 7) / temposNoMes.Count;
            d.DistribuicaoTempos = new List<ItemValor>
            {
                new("Mesmo dia", temposNoMes.Count(x => x == 0)),
                new("1 a 3 dias", temposNoMes.Count(x => x is >= 1 and <= 3)),
                new("4 a 7 dias", temposNoMes.Count(x => x is >= 4 and <= 7)),
                new("8 a 14 dias", temposNoMes.Count(x => x is >= 8 and <= 14)),
                new("15 a 30 dias", temposNoMes.Count(x => x is >= 15 and <= 30)),
                new("Mais de 30 dias", temposNoMes.Count(x => x > 30)),
            };
        }

        // ---- Ano ----
        for (var m = 1; m <= mes; m++)
        {
            var inicioM = new DateTime(ano, m, 1);
            var fimM = inicioM.AddMonths(1).AddDays(-1);
            if (fimM > referencia) fimM = referencia;
            d.RecebidosPorMes[m - 1] = todos.Count(p => NoMes(p.DataPedido, inicioM) && p.DataPedido.Date <= referencia);
            var concluidosM = concluidosAteRef.Where(p => NoMes(p.DataConclusao!.Value, inicioM)).ToList();
            d.ConcluidosPorMes[m - 1] = concluidosM.Count;
            d.EmAbertoFimPorMes[m - 1] = todos.Count(p => EmAbertoEm(p, fimM));
            d.TempoMedioPorMes[m - 1] = Media(Tempos(concluidosM));
        }

        // ---- Distribuição dos pedidos do mês ----
        d.PorAgrupamento = doMes.GroupBy(NomeAgrupamento)
            .Select(g => new ItemValor(g.Key, g.Count())).OrderByDescending(x => x.Valor).ThenBy(x => x.Nome).ToList();
        d.EscolasComMaisPedidos = doMes.GroupBy(p => LimparNome(p.Escola?.Nome))
            .Select(g => new ItemValor(g.Key, g.Count())).Where(x => x.Valor >= 2)
            .OrderByDescending(x => x.Valor).ThenBy(x => x.Nome).Take(8).ToList();

        // ---- Listas ----
        d.Concluidos = concluidosNoMes.Select(p => new PedidoLinha
        {
            DataPedido = p.DataPedido,
            DataConclusao = p.DataConclusao,
            Escola = LimparNome(p.Escola?.Nome),
            Agrupamento = NomeAgrupamento(p),
            Razao = Resumir(p.Razao),
            Estado = NomeEstado(EstadoPedido.Concluido),
            CorEstado = CorEstado(EstadoPedido.Concluido),
            Dias = p.DiasParaConclusaoExcluindoEspera ?? 0,
            DiasEspera = p.DiasEmEsperaAcumulados,
            NumeroSiga = p.NumeroSuporteSiga?.Trim() ?? "",
            DeMesAnterior = p.DataPedido.Date < inicioMes
        }).ToList();
        d.EmAberto = abertosFim.Select(p =>
        {
            var estado = EstadoNaReferencia(p);
            return new PedidoLinha
            {
                DataPedido = p.DataPedido,
                Escola = LimparNome(p.Escola?.Nome),
                Agrupamento = NomeAgrupamento(p),
                Razao = Resumir(p.Razao),
                Estado = NomeEstado(estado),
                CorEstado = CorEstado(estado),
                Dias = DiasAberto(p),
                DiasEspera = p.DiasEmEsperaAcumulados,
                NumeroSiga = p.NumeroSuporteSiga?.Trim() ?? "",
                Motivo = p.MotivoPendente?.Trim() ?? ""
            };
        }).ToList();

        return d;
    }

    private static string NomeAgrupamento(PedidoIntervencao p)
    {
        var a = p.Agrupamento ?? p.Escola?.Agrupamento;
        return a == null ? "—" : string.IsNullOrWhiteSpace(a.Abreviatura) ? a.Nome : a.Abreviatura!.Trim();
    }

    private static string LimparNome(string? nome) =>
        string.IsNullOrWhiteSpace(nome) ? "—" : Regex.Replace(nome.Trim(), @"\s+", " ").TrimEnd(',', '.', ';');

    /// <summary>Razão do pedido numa só linha e com um tamanho razoável para as tabelas.</summary>
    private static string Resumir(string? texto, int max = 170)
    {
        if (string.IsNullOrWhiteSpace(texto)) return "—";
        var t = Regex.Replace(texto.Trim(), @"\s+", " ");
        return t.Length <= max ? t : t[..(max - 1)].TrimEnd() + "…";
    }
}
