using LeiriaDISIA.Data;
using LeiriaDISIA.Models;
using Microsoft.EntityFrameworkCore;

namespace LeiriaDISIA.Services.RelatorioAnual;

/// <summary>
/// Reúne, a partir da base de dados, todos os números do Relatório Anual de Atividades (ver
/// <see cref="RelatorioAnualDados"/>). Só lê — não altera nada. Segue as mesmas regras do resto
/// da aplicação, para os números baterem certo com o Dashboard, os relatórios mensais e os
/// cartões dos módulos:
///  - intervenções válidas = não canceladas, pelo Ano/Mês da intervenção;
///  - tempos de pedidos sem contar o tempo "Em Espera" (PedidoIntervencao.DiasParaConclusaoExcluindoEspera);
///  - parque de equipamento = equipamento não abatido;
///  - computadores = tipos com "Computador", "Portátil" ou "Servidor" (mesma regra do Dashboard).
/// </summary>
public class RelatorioAnualColetor
{
    private readonly AppDbContext _db;

    public RelatorioAnualColetor(AppDbContext db) => _db = db;

    /// <param name="incluirAnoAnterior">Recolhe também os números do ano anterior (para o capítulo de
    /// comparação), se existirem intervenções registadas nesse ano.</param>
    public RelatorioAnualDados Recolher(int ano, string autor, string divisao, string telefone, string email,
        bool incluirAnoAnterior = true)
    {
        var dados = new RelatorioAnualDados
        {
            Ano = ano,
            Autor = autor,
            Divisao = divisao,
            Telefone = telefone,
            Email = email,
            DataGeracao = DateTime.Now
        };

        var inicioAno = new DateTime(ano, 1, 1);
        var fimAno = new DateTime(ano, 12, 31);

        // ---------------- Intervenções ----------------
        var intervencoes = _db.Intervencoes.AsNoTracking()
            .Include(i => i.Escola)
            .Include(i => i.Agrupamento)
            .Include(i => i.Categorias).ThenInclude(c => c.Categoria)
            .Where(i => i.Ano == ano && i.Estado != EstadoIntervencao.Cancelada)
            .ToList();

        // Ano em curso: os meses ainda por acontecer não contam como "zero" nas médias — conta-se
        // até ao último mês com intervenções registadas (no máximo, o mês atual).
        dados.UltimoMesComDados = ano < DateTime.Today.Year ? 12
            : ano > DateTime.Today.Year ? 0
            : Math.Clamp(intervencoes.Select(i => i.Mes).DefaultIfEmpty(DateTime.Today.Month).Max(), 1, DateTime.Today.Month);

        var di = dados.Intervencoes;
        di.Total = intervencoes.Count;
        foreach (var i in intervencoes)
        {
            if (i.Mes is >= 1 and <= 12) di.PorMes[i.Mes - 1]++;
            switch (i.Data.DayOfWeek)
            {
                case DayOfWeek.Saturday:
                case DayOfWeek.Sunday:
                    di.FimDeSemana++;
                    break;
                default:
                    di.PorDiaSemana[(int)i.Data.DayOfWeek - 1]++;
                    break;
            }
        }
        di.Fechadas = intervencoes.Count(i => i.Estado == EstadoIntervencao.Fechada);
        di.Pendentes = intervencoes.Count(i => i.Estado == EstadoIntervencao.Pendente);
        di.EmProgresso = intervencoes.Count(i => i.Estado == EstadoIntervencao.EmProgresso);
        di.EmEspera = intervencoes.Count(i => i.Estado == EstadoIntervencao.EmEspera);
        di.ComPedidoOrigem = intervencoes.Count(i => i.PedidoOrigemId != null);
        di.ComSuporteSiga = intervencoes.Count(i => !string.IsNullOrWhiteSpace(i.NumeroSuporteSiga));
        di.TotalAreasIntervencionadas = intervencoes.Sum(i => i.Categorias.Count(c => c.Categoria != null));

        var anoAnterior = _db.Intervencoes.AsNoTracking()
            .Where(i => i.Ano == ano - 1 && i.Estado != EstadoIntervencao.Cancelada)
            .Select(i => i.Mes)
            .ToList();
        if (anoAnterior.Count > 0)
        {
            di.TotalAnoAnterior = anoAnterior.Count;
            di.PorMesAnoAnterior = new int[12];
            foreach (var m in anoAnterior.Where(m => m is >= 1 and <= 12))
                di.PorMesAnoAnterior[m - 1]++;
        }

        // ---------------- Escolas ----------------
        var escolas = _db.Escolas.AsNoTracking().Where(e => e.Estado != EstadosEscola.Desativada).ToList();
        var idsIntervencionadas = intervencoes.Select(i => i.EscolaId).ToHashSet();
        dados.Escolas.TotalAtivas = escolas.Count;
        dados.Escolas.Intervencionadas = escolas.Count(e => idsIntervencionadas.Contains(e.Id));
        dados.Escolas.PorTipo = escolas
            .GroupBy(e => string.IsNullOrWhiteSpace(e.Tipo) ? "(Sem tipo)" : e.Tipo.Trim())
            .Select(g => new DadosTipoEstabelecimento
            {
                Tipo = g.Key,
                Total = g.Count(),
                Intervencionadas = g.Count(e => idsIntervencionadas.Contains(e.Id)),
                Intervencoes = intervencoes.Count(i => g.Any(e => e.Id == i.EscolaId))
            })
            .OrderByDescending(t => t.Intervencoes).ThenByDescending(t => t.Total)
            .ToList();
        var intervencoesPorEscola = intervencoes.GroupBy(i => i.EscolaId).Select(g => g.Count()).ToList();
        dados.Escolas.DistribuicaoPorEscola = new List<ItemValor>
        {
            new("1 intervenção", intervencoesPorEscola.Count(n => n == 1)),
            new("2 a 3", intervencoesPorEscola.Count(n => n is >= 2 and <= 3)),
            new("4 a 5", intervencoesPorEscola.Count(n => n is >= 4 and <= 5)),
            new("6 a 9", intervencoesPorEscola.Count(n => n is >= 6 and <= 9)),
            new("10 ou mais", intervencoesPorEscola.Count(n => n >= 10)),
        };

        // ---------------- Categorias ----------------
        var categorias = _db.CategoriasIntervencao.AsNoTracking().ToList();
        dados.Categorias = categorias
            .Select(cat =>
            {
                var comCategoria = intervencoes.Where(i => i.Categorias.Any(c => c.CategoriaIntervencaoId == cat.Id)).ToList();
                var porMes = new int[12];
                foreach (var i in comCategoria.Where(i => i.Mes is >= 1 and <= 12)) porMes[i.Mes - 1]++;
                return new DadosCategoria
                {
                    Nome = cat.Nome,
                    CorHex = string.IsNullOrWhiteSpace(cat.CorHex) ? "#1F4E79" : cat.CorHex,
                    Total = comCategoria.Count,
                    PorMes = porMes
                };
            })
            .Where(c => c.Total > 0)
            .OrderByDescending(c => c.Total)
            .ToList();

        // ---------------- Agrupamentos ----------------
        var agrupamentos = _db.Agrupamentos.AsNoTracking().OrderBy(a => a.Nome).ToList();
        DadosAgrupamento ConstruirAgrupamento(string nome, string abreviatura, List<Intervencao> lista, int escolasNoAgrupamento)
        {
            var porMes = new int[12];
            foreach (var i in lista.Where(i => i.Mes is >= 1 and <= 12)) porMes[i.Mes - 1]++;
            return new DadosAgrupamento
            {
                Nome = nome,
                Abreviatura = abreviatura,
                Intervencoes = lista.Count,
                EscolasNoAgrupamento = escolasNoAgrupamento,
                EscolasIntervencionadas = lista.Select(i => i.EscolaId).Distinct().Count(),
                PorMes = porMes,
                PorCategoria = dados.Categorias
                    .Select(cat => lista.Count(i => i.Categorias.Any(c => c.Categoria?.Nome == cat.Nome)))
                    .ToArray()
            };
        }

        dados.Agrupamentos = agrupamentos
            .Select(a => ConstruirAgrupamento(
                a.Nome,
                string.IsNullOrWhiteSpace(a.Abreviatura) ? a.Nome : a.Abreviatura!,
                intervencoes.Where(i => i.AgrupamentoId == a.Id).ToList(),
                escolas.Count(e => e.AgrupamentoId == a.Id)))
            .ToList();
        var semAgrupamento = intervencoes.Where(i => i.AgrupamentoId == null).ToList();
        if (semAgrupamento.Count > 0)
            dados.Agrupamentos.Add(ConstruirAgrupamento("(Sem Agrupamento)", "S/A", semAgrupamento,
                escolas.Count(e => e.AgrupamentoId == null)));
        dados.Agrupamentos = dados.Agrupamentos.OrderByDescending(a => a.Intervencoes).ToList();

        // ---------------- Escolas com mais intervenções ----------------
        dados.TopEscolas = intervencoes
            .GroupBy(i => i.EscolaId)
            .Select(g =>
            {
                var escola = g.First().Escola;
                var categoriaPrincipal = g.SelectMany(i => i.Categorias)
                    .Where(c => c.Categoria != null)
                    .GroupBy(c => c.Categoria!.Nome)
                    .OrderByDescending(x => x.Count())
                    .Select(x => x.Key)
                    .FirstOrDefault() ?? "—";
                return new DadosEscolaTop
                {
                    Nome = LimparNome(escola?.Nome),
                    Agrupamento = g.First().Agrupamento?.Abreviatura ?? g.First().Agrupamento?.Nome ?? "—",
                    Tipo = escola?.Tipo ?? "",
                    Intervencoes = g.Count(),
                    CategoriaPrincipal = categoriaPrincipal,
                    UltimaIntervencao = g.Max(i => i.Data)
                };
            })
            .OrderByDescending(e => e.Intervencoes).ThenBy(e => e.Nome)
            .Take(10)
            .ToList();

        // ---------------- Pedidos de Intervenção ----------------
        var pedidos = _db.PedidosIntervencao.AsNoTracking().ToList();
        var pedidosAno = pedidos.Where(p => p.DataPedido.Year == ano).ToList();
        var dp = dados.Pedidos;
        dp.Recebidos = pedidosAno.Count;
        dp.Concluidos = pedidosAno.Count(p => p.Estado == EstadoPedido.Concluido);
        dp.Cancelados = pedidosAno.Count(p => p.Estado == EstadoPedido.Cancelado);
        dp.EmAberto = pedidosAno.Count(p => p.EstaEmAberto);
        dp.EmAbertoHaMaisDe21Dias = pedidosAno.Count(p => p.EstaEmAberto && p.DiasEmAberto > 21);
        foreach (var p in pedidosAno) dp.RecebidosPorMes[p.DataPedido.Month - 1]++;
        foreach (var p in pedidos.Where(p => p.Estado == EstadoPedido.Concluido && p.DataConclusao?.Year == ano))
            dp.ConcluidosPorMes[p.DataConclusao!.Value.Month - 1]++;

        var tempos = pedidos
            .Where(p => p.Estado == EstadoPedido.Concluido && p.DataConclusao?.Year == ano)
            .Select(p => p.DiasParaConclusaoExcluindoEspera)
            .Where(d => d != null)
            .Select(d => Math.Max(0, d!.Value))
            .OrderBy(d => d)
            .ToList();
        if (tempos.Count > 0)
        {
            dp.TempoMedioDias = tempos.Average();
            dp.TempoMedianoDias = tempos.Count % 2 == 1
                ? tempos[tempos.Count / 2]
                : (tempos[tempos.Count / 2 - 1] + tempos[tempos.Count / 2]) / 2.0;
            dp.PercentagemAte7Dias = 100.0 * tempos.Count(d => d <= 7) / tempos.Count;
            dp.DistribuicaoTempos = new List<ItemValor>
            {
                new("Mesmo dia", tempos.Count(d => d == 0)),
                new("1 a 3 dias", tempos.Count(d => d is >= 1 and <= 3)),
                new("4 a 7 dias", tempos.Count(d => d is >= 4 and <= 7)),
                new("8 a 14 dias", tempos.Count(d => d is >= 8 and <= 14)),
                new("15 a 30 dias", tempos.Count(d => d is >= 15 and <= 30)),
                new("Mais de 30 dias", tempos.Count(d => d > 30)),
            };
        }

        // ---------------- Equipamento ----------------
        var equipamentos = _db.Equipamentos.AsNoTracking().ToList();
        var parque = equipamentos.Where(e => e.Estado != EstadosEquipamento.Abatido).ToList();
        var de = dados.Equipamento;
        de.TotalParque = parque.Count;
        de.PorTipo = parque
            .GroupBy(e => NormalizarTipo(e.Tipo))
            .Select(g => new ItemValor(g.Key, g.Count()))
            .OrderByDescending(t => t.Valor)
            .ToList();

        de.SemDataAquisicao = parque.Count(e => e.DataAquisicao == null);
        var idades = parque.Where(e => e.DataAquisicao != null)
            .Select(e => ano - e.DataAquisicao!.Value.Year)
            .ToList();
        de.IdadeFaixas = new List<ItemValor>
        {
            new("Até 2 anos", idades.Count(i => i <= 2)),
            new("3 a 5 anos", idades.Count(i => i is >= 3 and <= 5)),
            new("6 a 8 anos", idades.Count(i => i is >= 6 and <= 8)),
            new("9 a 12 anos", idades.Count(i => i is >= 9 and <= 12)),
            new("Mais de 12 anos", idades.Count(i => i > 12)),
        };

        var computadores = parque.Where(e => EhComputador(e.Tipo)).ToList();
        de.Computadores = computadores.Count;
        de.SistemasOperativos = computadores
            .GroupBy(e => NormalizarSistemaOperativo(e.SistemaOperativo))
            .Select(g => new ItemValor(g.Key, g.Count()))
            .OrderByDescending(s => s.Nome == "Não indicado" ? -1 : s.Valor)
            .ToList();
        de.ComputadoresWindows10 = computadores.Count(e => NormalizarSistemaOperativo(e.SistemaOperativo) == "Windows 10");
        de.ComputadoresWindows11 = computadores.Count(e => NormalizarSistemaOperativo(e.SistemaOperativo) == "Windows 11");

        foreach (var e in parque)
        {
            switch (e.Obsolescencia.Nivel)
            {
                case NivelObsolescencia.Atual: de.ObsolescenciaAtual++; break;
                case NivelObsolescencia.AMonitorizar: de.ObsolescenciaAMonitorizar++; break;
                case NivelObsolescencia.Obsoleto: de.ObsolescenciaObsoleto++; break;
                default: de.ObsolescenciaSemDados++; break;
            }
        }

        var novos = _db.IntervencaoEquipamentosNovos.AsNoTracking()
            .Include(n => n.Intervencao)
            .Include(n => n.Equipamento)
            .Where(n => n.Intervencao != null && n.Intervencao.Ano == ano && n.Intervencao.Estado != EstadoIntervencao.Cancelada)
            .ToList();
        de.NovosEntregues = novos.Count;
        de.EscolasComEquipamentoNovo = novos.Select(n => n.Intervencao!.EscolaId).Distinct().Count();
        de.NovosPorTipo = novos
            .GroupBy(n => NormalizarTipo(n.Equipamento?.Tipo))
            .Select(g => new ItemValor(g.Key, g.Count()))
            .OrderByDescending(t => t.Valor)
            .ToList();

        var recolhas = _db.EquipamentosRecolhidos.AsNoTracking()
            .Where(r => r.DataRecolha >= inicioAno && r.DataRecolha < fimAno.AddDays(1))
            .ToList();
        de.Recolhas = recolhas.Count;
        de.RecolhasEntregues = recolhas.Count(r => r.EstaEntregue);
        de.RecolhasAbatidas = recolhas.Count(r => r.EstaAbatido);
        de.RecolhasPendentes = recolhas.Count(r => r.DataEntrega == null);
        foreach (var r in recolhas) de.RecolhasPorMes[r.DataRecolha.Month - 1]++;
        var temposReparacao = recolhas
            .Where(r => r.EstaEntregue && r.DataEntrega != null)
            .Select(r => Math.Max(0, (r.DataEntrega!.Value.Date - r.DataRecolha.Date).TotalDays))
            .ToList();
        if (temposReparacao.Count > 0) de.TempoMedioReparacaoDias = temposReparacao.Average();

        de.Abates = _db.EquipamentosAbatidos.AsNoTracking()
            .Count(a => a.DataAbate >= inicioAno && a.DataAbate < fimAno.AddDays(1));

        // ---------------- Atividades DISIA ----------------
        var atividades = _db.AtividadesDisia.AsNoTracking()
            .Include(a => a.Categoria)
            .Where(a => a.Ano == ano)
            .ToList();
        var da = dados.AtividadesDisia;
        da.Registos = atividades.Count;
        da.Total = atividades.Sum(a => Math.Max(1, a.Quantidade));
        da.Concluidas = atividades.Where(a => a.Estado == EstadoIntervencao.Fechada).Sum(a => Math.Max(1, a.Quantidade));
        foreach (var a in atividades.Where(a => a.Mes is >= 1 and <= 12)) da.PorMes[a.Mes - 1] += Math.Max(1, a.Quantidade);
        da.PorCategoria = atividades
            .GroupBy(a => a.Categoria?.Nome ?? "Outros")
            .Select(g => new ItemValorCor(g.Key, g.Sum(a => Math.Max(1, a.Quantidade)),
                g.First().Categoria?.CorHex ?? "#64748B"))
            .OrderByDescending(c => c.Valor)
            .ToList();

        // ---------------- SIGA ----------------
        dados.Siga.Meses = _db.RelatoriosMensaisDados.AsNoTracking()
            .Where(r => r.Ano == ano)
            .OrderBy(r => r.Mes)
            .Select(r => new DadosSigaMes
            {
                Mes = r.Mes,
                Tipificacao = r.TotalAlteracaoTipificacao,
                EstadoTickets = r.TotalEstadoTickets,
                Passwords = r.TotalAlteracaoPasswords,
                Utilizadores = r.TotalUtilizadoresCriados
            })
            .ToList()
            .Where(m => m.Total > 0)
            .ToList();

        // ---------------- Logística ----------------
        var dl = dados.Logistica;
        var comDistancia = escolas.Where(e => e.DistanciaKmSede is > 0).ToList();
        if (comDistancia.Count > 0)
        {
            dl.DistanciaMediaKm = comDistancia.Average(e => e.DistanciaKmSede!.Value);
            var maisDistante = comDistancia.OrderByDescending(e => e.DistanciaKmSede).First();
            dl.EscolaMaisDistante = LimparNome(maisDistante.Nome);
            dl.EscolaMaisDistanteKm = maisDistante.DistanciaKmSede;
        }
        var deslocacoes = intervencoes
            .Select(i => (Dia: i.Data.Date, i.EscolaId, Km: i.Escola?.DistanciaKmSede))
            .DistinctBy(d => (d.Dia, d.EscolaId))
            .ToList();
        dl.Deslocacoes = deslocacoes.Count;
        dl.DeslocacoesComDistancia = deslocacoes.Count(d => d.Km is > 0);
        dl.KmEstimados = deslocacoes.Where(d => d.Km is > 0).Sum(d => 2 * d.Km!.Value);
        dl.DiasComIntervencoes = deslocacoes.Select(d => d.Dia).Distinct().Count();

        // ---------------- Ano anterior (comparação) ----------------
        // Recalculado a partir dos registos atuais da aplicação, com exatamente as mesmas regras —
        // não depende de nenhum relatório guardado. Só quando há intervenções nesse ano.
        if (incluirAnoAnterior && _db.Intervencoes.Any(i => i.Ano == ano - 1 && i.Estado != EstadoIntervencao.Cancelada))
            dados.AnoAnterior = Recolher(ano - 1, autor, divisao, telefone, email, incluirAnoAnterior: false);

        return dados;
    }

    /// <summary>Nome sem espaços repetidos (há nomes de escolas registados com espaços duplos, ex.:
    /// "Escola Básica  de Pinheiros"), para ficarem limpos nas tabelas e textos do relatório.</summary>
    private static string LimparNome(string? nome) =>
        string.IsNullOrWhiteSpace(nome) ? "—" : System.Text.RegularExpressions.Regex.Replace(nome.Trim(), @"\s+", " ");

    /// <summary>Mesma regra do Dashboard (DashboardService.IsComputador).</summary>
    private static bool EhComputador(string? tipo) =>
        tipo != null && (
            tipo.Contains("Computador", StringComparison.OrdinalIgnoreCase) ||
            tipo.Contains("Portátil", StringComparison.OrdinalIgnoreCase) ||
            tipo.Contains("Servidor", StringComparison.OrdinalIgnoreCase));

    /// <summary>Tipo de equipamento com a primeira letra maiúscula (há tipos registados em
    /// minúsculas, ex.: "switch", "router"), para os gráficos e tabelas ficarem uniformes.</summary>
    private static string NormalizarTipo(string? tipo)
    {
        if (string.IsNullOrWhiteSpace(tipo)) return "Sem tipo";
        var t = tipo.Trim();
        return char.ToUpper(t[0]) + t[1..];
    }

    /// <summary>Agrupa as variantes do sistema operativo (ex.: "Windows 10" e "Windows 10 Pro")
    /// pela versão, que é o que interessa para o fim de suporte.</summary>
    private static string NormalizarSistemaOperativo(string? so)
    {
        if (string.IsNullOrWhiteSpace(so)) return "Não indicado";
        if (so.Contains("Windows 11", StringComparison.OrdinalIgnoreCase)) return "Windows 11";
        if (so.Contains("Windows 10", StringComparison.OrdinalIgnoreCase)) return "Windows 10";
        if (so.Contains("Windows 7", StringComparison.OrdinalIgnoreCase)) return "Windows 7";
        if (so.Contains("Windows 8", StringComparison.OrdinalIgnoreCase)) return "Windows 8";
        if (so.Contains("Linux", StringComparison.OrdinalIgnoreCase)
            || so.Contains("Ubuntu", StringComparison.OrdinalIgnoreCase)) return "Linux";
        if (so.Contains("mac", StringComparison.OrdinalIgnoreCase)) return "macOS";
        return so.Trim();
    }
}
