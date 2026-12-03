using System.Text.RegularExpressions;
using LeiriaDISIA.Data;
using LeiriaDISIA.Models;
using LeiriaDISIA.Services.RelatorioAnual;
using Microsoft.EntityFrameworkCore;

namespace LeiriaDISIA.Services.RelatorioPedidos;

/// <summary>
/// Reúne o Guia de Visitas a partir dos pedidos visíveis no módulo Pedidos (o filtro ativo), agrupados
/// por escola na ordem em que aparecem na grelha. Só lê a base de dados.
/// </summary>
public class GuiaVisitasColetor
{
    private readonly AppDbContext _db;
    public GuiaVisitasColetor(AppDbContext db) => _db = db;

    public GuiaVisitasDados Recolher(IReadOnlyList<int> idsPedidos, string autor, string divisao)
    {
        var ids = idsPedidos.ToList();
        var pedidos = _db.PedidosIntervencao.AsNoTracking()
            .Include(p => p.Escola).ThenInclude(e => e!.Agrupamento)
            .Include(p => p.Agrupamento)
            .Where(p => ids.Contains(p.Id))
            .ToList();
        var ordem = ids.Select((id, i) => (id, i)).ToDictionary(x => x.id, x => x.i);
        pedidos = pedidos.OrderBy(p => ordem.GetValueOrDefault(p.Id)).ToList();

        var escolaIds = pedidos.Select(p => p.EscolaId).Distinct().ToList();
        var contactos = _db.Contactos.AsNoTracking().Where(c => c.EscolaId != null && escolaIds.Contains(c.EscolaId.Value)).ToList();
        var equipamentos = _db.Equipamentos.AsNoTracking()
            .Where(e => e.EscolaId != null && escolaIds.Contains(e.EscolaId.Value) && e.Estado != EstadosEquipamento.Abatido)
            .ToList();
        var recolhas = _db.EquipamentosRecolhidos.AsNoTracking()
            .Include(r => r.Equipamento)
            .Where(r => r.DataEntrega == null && r.Equipamento != null && r.Equipamento.EscolaId != null && escolaIds.Contains(r.Equipamento.EscolaId.Value))
            .ToList();
        var intervencoes = _db.Intervencoes.AsNoTracking()
            .Include(i => i.Categorias).ThenInclude(c => c.Categoria)
            .Where(i => escolaIds.Contains(i.EscolaId) && i.Estado != EstadoIntervencao.Cancelada)
            .ToList();

        var d = Montar(pedidos, contactos, equipamentos, recolhas, intervencoes, DateTime.Today);
        d.Autor = autor;
        d.Divisao = divisao;
        return d;
    }

    public static GuiaVisitasDados Montar(IReadOnlyList<PedidoIntervencao> pedidos, IReadOnlyList<Contacto> contactos,
        IReadOnlyList<Equipamento> equipamentos, IReadOnlyList<EquipamentoRecolhido> recolhas,
        IReadOnlyList<Intervencao> intervencoes, DateTime hoje)
    {
        var d = new GuiaVisitasDados();
        var numero = 0;
        foreach (var grupo in pedidos.GroupBy(p => p.EscolaId))
        {
            var e = grupo.First().Escola;
            var a = grupo.First().Agrupamento ?? e?.Agrupamento;
            var ev = new EscolaVisita
            {
                Numero = ++numero,
                Nome = Limpar(e?.Nome),
                Tipo = e?.Tipo?.Trim() ?? "",
                Agrupamento = a == null ? "—" : string.IsNullOrWhiteSpace(a.Abreviatura) ? a.Nome : a.Abreviatura!.Trim(),
                AgrupamentoNome = a?.Nome?.Trim() ?? "",
                ContactoAgrupamento = a == null ? "" : string.Join("  ·  ", new[] { a.Contacto1, a.Email1 }.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s!.Trim())),
                Morada = MoradaLimpa(e?.Morada),
                CodigoPostalLocalidade = string.Join(" ", new[] { e?.CodigoPostal, e?.Localidade }.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s!.Trim())),
                Freguesia = e?.Freguesia?.Trim() ?? "",
                Telefone = e?.Telefone?.Trim() ?? "",
                Email = e?.Email?.Trim() ?? "",
                Latitude = e?.Latitude,
                Longitude = e?.Longitude,
                DistanciaKm = e?.DistanciaKmSede is > 0 ? e.DistanciaKmSede : null,
                Infraestrutura = e == null ? "" : Infraestrutura(e)
            };

            ev.Contactos = contactos.Where(c => c.EscolaId == grupo.Key)
                .Select(c => new ContactoVisita
                {
                    Nome = c.Nome.Trim(),
                    Funcao = c.Funcao?.Trim() ?? "",
                    Telefones = string.Join(" / ", new[] { c.Telefone, c.Telemovel }.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s!.Trim())),
                    Email = c.Email?.Trim() ?? ""
                }).ToList();

            var daEscola = equipamentos.Where(x => x.EscolaId == grupo.Key).ToList();
            ev.Parque = daEscola.Where(x => x.Estado != EstadosEquipamento.AguardaEntrega)
                .GroupBy(x => Tipo(x.Tipo)).Select(g => new ItemValor(g.Key, g.Count()))
                .OrderByDescending(x => x.Valor).ThenBy(x => x.Nome).ToList();

            var recolhasEscola = recolhas.Where(r => r.Equipamento?.EscolaId == grupo.Key).ToList();
            var idsJaListados = new HashSet<int>();
            foreach (var r in recolhasEscola.Where(r => r.PodeSerEntregue))
            {
                idsJaListados.Add(r.EquipamentoId);
                ev.ParaLevar.Add(new ItemLevar { Descricao = DescreverEquipamento(r.Equipamento!), Detalhe = $"reparado — devolver (recolhido a {r.DataRecolha:dd/MM/yyyy})" });
            }
            foreach (var x in daEscola.Where(x => x.Estado == EstadosEquipamento.AguardaEntrega && !idsJaListados.Contains(x.Id)))
                ev.ParaLevar.Add(new ItemLevar { Descricao = DescreverEquipamento(x), Detalhe = "a entregar à escola" });
            foreach (var r in recolhasEscola.Where(r => !r.PodeSerEntregue))
                ev.EmReparacao.Add(new ItemLevar { Descricao = DescreverEquipamento(r.Equipamento!), Detalhe = $"{r.Estado.ToLowerInvariant()} desde {r.DataRecolha:dd/MM/yyyy}" });

            var ultima = intervencoes.Where(i => i.EscolaId == grupo.Key && i.Data.Year >= 2000).OrderByDescending(i => i.Data).FirstOrDefault();
            if (ultima != null)
            {
                ev.UltimaIntervencao = ultima.Data;
                var areas = string.Join(", ", ultima.Categorias.Where(c => c.Categoria != null).Select(c => c.Categoria!.Nome).Distinct());
                var descricao = Resumir(ultima.Descricao, 140);
                ev.UltimaIntervencaoResumo = string.Join(" — ", new[] { areas, descricao == "—" ? "" : descricao }.Where(s => s.Length > 0));
            }

            ev.Pedidos = grupo.Select(p => new PedidoVisita
            {
                DataPedido = p.DataPedido,
                DiasEmAberto = Math.Max(0, ((p.DataConclusao ?? hoje) - p.DataPedido).Days),
                Estado = RelatorioPedidosColetor.NomeEstado(p.Estado),
                CorEstado = RelatorioPedidosColetor.CorEstado(p.Estado),
                EmAberto = p.EstaEmAberto,
                NumeroSiga = p.NumeroSuporteSiga?.Trim() ?? "",
                Solicitante = p.Solicitante?.Trim() ?? "",
                ContactoSolicitante = p.ContactoSolicitante?.Trim() ?? "",
                Razao = string.IsNullOrWhiteSpace(p.Razao) ? "—" : Regex.Replace(p.Razao.Trim(), @"[ \t]+", " "),
                Motivo = p.MotivoPendente?.Trim() ?? "",
                Observacoes = p.Observacoes?.Trim() ?? "",
                DuracaoMinutos = p.DuracaoEstimadaMinutos is > 0 ? p.DuracaoEstimadaMinutos : null,
                Prioridade = p.Prioridade.ToString(),
                ObrigatorioNaRota = p.ObrigatorioNaRota
            }).ToList();

            d.Escolas.Add(ev);
        }
        return d;
    }

    private static string Infraestrutura(Escola e)
    {
        var partes = new List<string>();
        partes.Add(e.TemInternetFibra ? (string.IsNullOrWhiteSpace(e.VelocidadeFibra) ? "Fibra ótica" : $"Fibra ótica ({e.VelocidadeFibra!.Trim()})") : "Sem fibra ótica");
        if (e.TemVPN) partes.Add("VPN");
        if (e.TemCCTV) partes.Add("Videovigilância");
        if (e.NumeroSalas is > 0) partes.Add($"{e.NumeroSalas} salas");
        if (e.NumeroAlunos is > 0) partes.Add($"{e.NumeroAlunos} alunos");
        return string.Join("  ·  ", partes);
    }

    private static string DescreverEquipamento(Equipamento x)
    {
        var nome = string.Join(" ", new[] { Tipo(x.Tipo), x.Marca, x.Modelo }.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s!.Trim()));
        var ids = string.Join(" · ", new[]
        {
            string.IsNullOrWhiteSpace(x.NumeroInventario) ? null : $"Inv. {x.NumeroInventario!.Trim()}",
            string.IsNullOrWhiteSpace(x.NumeroSerie) ? null : $"S/N {x.NumeroSerie!.Trim()}"
        }.Where(s => s != null));
        return ids.Length > 0 ? $"{nome} ({ids})" : nome;
    }

    private static string Tipo(string? tipo)
    {
        if (string.IsNullOrWhiteSpace(tipo)) return "Equipamento";
        var t = tipo.Trim();
        return char.ToUpper(t[0]) + t[1..];
    }

    /// <summary>Algumas moradas foram importadas como "Nome da escola, Leiria, Portugal": fica só o que é morada.</summary>
    private static string MoradaLimpa(string? morada)
    {
        if (string.IsNullOrWhiteSpace(morada)) return "";
        var m = Regex.Replace(morada.Trim(), @",\s*Portugal$", "", RegexOptions.IgnoreCase);
        return Regex.Replace(m, @"\s+", " ");
    }

    private static string Limpar(string? nome) =>
        string.IsNullOrWhiteSpace(nome) ? "—" : Regex.Replace(nome.Trim(), @"\s+", " ").TrimEnd(',', '.', ';');

    private static string Resumir(string? texto, int max)
    {
        if (string.IsNullOrWhiteSpace(texto)) return "—";
        var t = Regex.Replace(texto.Trim(), @"\s+", " ");
        return t.Length <= max ? t : t[..(max - 1)].TrimEnd() + "…";
    }
}
