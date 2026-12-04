using System.Globalization;
using System.Text.Json;
using LeiriaDISIA.Data;
using LeiriaDISIA.Models;
using LeiriaDISIA.Services.RelatorioDiscos;
using LeiriaDISIA.Services.RelatorioMensal;
using Microsoft.EntityFrameworkCore;

namespace LeiriaDISIA.Services.Dashboard;

/// <summary>
/// Reúne os dados do Centro de Controlo (disposição larga do Dashboard). Reaproveita as mesmas
/// fontes e regras já validadas noutros pontos da aplicação, para os números baterem certo:
///  - <see cref="DashboardService"/> — totais de escolas, edifícios, parque e equipamento recolhido;
///  - <see cref="RelatorioMensalColetor"/> (mês corrente) — intervenções, mapa, categorias,
///    agrupamentos, pedidos, atividades da DISIA e SIGA;
///  - <see cref="RelatorioDiscosColetor"/> — discos HDD/SSD/NVMe;
///  - índice de obsolescência de cada equipamento (<see cref="ObsolescenciaService"/>).
/// Só lê a base de dados.
/// </summary>
public class CentroControloService
{
    private static readonly CultureInfo Pt = new("pt-PT");
    private static readonly string[] Meses =
        { "janeiro", "fevereiro", "março", "abril", "maio", "junho", "julho", "agosto", "setembro", "outubro", "novembro", "dezembro" };

    private readonly AppDbContext _db;
    public CentroControloService(AppDbContext db) => _db = db;

    public static readonly JsonSerializerOptions OpcoesJson = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        // os textos vão dentro de um <script>: "<" escapado evita fechar o script por engano
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.Default
    };

    public string GerarJson(DateTime? agora = null) => JsonSerializer.Serialize(Gerar(agora), OpcoesJson);

    public CentroControloDados Gerar(DateTime? agora = null)
    {
        var momento = agora ?? DateTime.Now;
        var hoje = momento.Date;
        var ano = hoje.Year;
        var mes = hoje.Month;

        var resumo = new DashboardService(_db).Gerar(ano);
        var mensal = new RelatorioMensalColetor(_db).Recolher(ano, mes, "", "", "", "");
        var discos = new RelatorioDiscosColetor(_db).Recolher("", "", "", "");

        var parque = _db.Equipamentos.AsNoTracking().Where(e => e.Estado != EstadosEquipamento.Abatido).ToList();
        int Conta(params string[] palavras) =>
            parque.Count(e => e.Tipo != null && palavras.Any(p => e.Tipo.Contains(p, StringComparison.OrdinalIgnoreCase)));

        var obso = new ObsoCc();
        foreach (var e in parque)
        {
            switch (e.Obsolescencia.Nivel)
            {
                case NivelObsolescencia.Atual: obso.Atual++; break;
                case NivelObsolescencia.AMonitorizar: obso.Monit++; break;
                case NivelObsolescencia.Obsoleto: obso.Obsoleto++; break;
                default: obso.Sem++; break;
            }
        }

        // Quilómetros por mês (deslocações ida e volta, uma por escola e por dia — mesma regra dos relatórios)
        var kmPorMes = new double[12];
        var deslocacoes = _db.Intervencoes.AsNoTracking()
            .Include(i => i.Escola)
            .Where(i => i.Ano == ano && i.Estado != EstadoIntervencao.Cancelada && i.Data < hoje.AddDays(1))
            .Select(i => new { i.Mes, Dia = i.Data.Date, i.EscolaId, Km = i.Escola != null ? i.Escola.DistanciaKmSede : null })
            .ToList()
            .DistinctBy(x => (x.Dia, x.EscolaId));
        foreach (var x in deslocacoes.Where(x => x.Mes is >= 1 and <= 12 && x.Km is > 0))
            kmPorMes[x.Mes - 1] += 2 * x.Km!.Value;

        var recentes = _db.AtividadesDisia.AsNoTracking()
            .Include(a => a.Categoria)
            .Where(a => a.Data <= hoje)
            .OrderByDescending(a => a.Data).ThenByDescending(a => a.Id)
            .Take(6)
            .ToList();

        // Mesmo período do mês anterior (dia 1 até ao dia de hoje), para comparar um mês ainda em curso
        var mesAnterior = new DateTime(ano, mes, 1).AddMonths(-1);
        var diaLimite = Math.Min(hoje.Day, DateTime.DaysInMonth(mesAnterior.Year, mesAnterior.Month));
        var intervAntParcial = _db.Intervencoes.AsNoTracking()
            .Where(i => i.Ano == mesAnterior.Year && i.Mes == mesAnterior.Month && i.Estado != EstadoIntervencao.Cancelada)
            .Select(i => i.Data).ToList()
            .Count(dt => dt.Day <= diaLimite);
        var disiaAntParcial = _db.AtividadesDisia.AsNoTracking()
            .Where(a => a.Ano == mesAnterior.Year && a.Mes == mesAnterior.Month)
            .Select(a => new { a.Data, a.Quantidade }).ToList()
            .Where(a => a.Data.Day <= diaLimite).Sum(a => Math.Max(1, a.Quantidade));

        // v16.44: histórico com as mesmas regras do total do ano (sem canceladas, sem datas
        // inválidas como 1900 nem datas futuras) — antes contava tudo e ficava com mais 1 do que
        // "Intervenções em 2026" mesmo sem haver intervenções de outros anos.
        var datasValidas = _db.Intervencoes.AsNoTracking()
            .Where(i => i.Estado != EstadoIntervencao.Cancelada)
            .Select(i => i.Data).ToList();
        var historicoValido = datasValidas.Count(dt => dt.Year >= 2000 && dt.Date <= hoje);

        var d = new CentroControloDados
        {
            RefTexto = $"situação a {hoje.ToString("d 'de' MMMM 'de' yyyy", Pt)}",
            Hora = momento.ToString("HH:mm"),
            Ano = ano,
            MesNum = mes,
            MesNome = Meses[mes - 1],
            MesAnteriorNome = Meses[(mes + 10) % 12],
            MesesDecorridos = mes,
            DiaHoje = hoje.Day,
            MesCompleto = hoje.Day == DateTime.DaysInMonth(ano, mes),
            IntervMesAntParcial = intervAntParcial,
            DisiaAntParcial = disiaAntParcial,

            TotalHistorico = historicoValido,
            HistoricoPorRever = datasValidas.Count - historicoValido,
            IntervAno = mensal.IntervencoesAno,
            IntervMes = mensal.Intervencoes,
            IntervMesAnt = mensal.IntervencoesMesAnterior,
            PorMes = mensal.IntervencoesPorMesAno,
            PorDia = mensal.IntervencoesPorDia,
            DisiaPorDia = mensal.DisiaPorDia,
            DisiaPorMes = mensal.DisiaPorMesAno,
            KmPorMes = kmPorMes.Select(k => Math.Round(k)).ToArray(),
            EscolasAno = mensal.EscolasApoiadasAno,
            EscolasMes = mensal.EscolasApoiadas,
            EscolasAtivas = resumo.TotalEscolas,
            Edificios = resumo.TotalEdificios,
            Agrupamentos = resumo.TotalAgrupamentos,
            JiIntegrados = resumo.TotalJiIntegrados,
            JiIsolados = resumo.TotalJiIsolados,

            CatAno = mensal.CategoriasAno.Select(c => new ItemCor { N = c.Nome, V = c.Valor, Cor = c.CorHex }).ToList(),
            CatMes = mensal.Categorias.Select(c => new ItemCor { N = c.Nome, V = c.Valor, Cor = c.CorHex }).ToList(),
            AgrAno = mensal.AgrupamentosAno.Select(a => new AgrupamentoAnoCc { A = a.Abreviatura, V = a.Total, Pm = a.PorMes }).ToList(),
            Pontos = mensal.Pontos.Select(p => new PontoCc
            {
                Lat = Math.Round(p.Latitude, 5), Lon = Math.Round(p.Longitude, 5), Ano = p.IntervencoesAno, Mes = p.IntervencoesMes, N = p.Nome
            }).ToList(),
            Freg = MapaLeiriaDados.Freguesias.Select(f => new FreguesiaCc { Nome = f.NomeCurto, C = f.LonLat }).ToList(),
            TopEscolas = mensal.TopEscolasAno.Select(e => new EscolaCc { N = e.Nome, A = e.Agrupamento, V = e.Intervencoes }).ToList(),

            DisiaMes = mensal.DisiaServicos,
            DisiaAnt = mensal.DisiaMesAnterior,
            DisiaCat = mensal.DisiaPorCategoria.Select(c => new ItemCor { N = c.Nome, V = c.Valor, Cor = c.CorHex }).ToList(),
            DisiaRecentes = recentes.Select(a => new AtividadeCc
            {
                D = a.Data.ToString("dd/MM"),
                L = string.IsNullOrWhiteSpace(a.Local) ? (a.Categoria?.Nome ?? "DISIA") : a.Local!.Trim(),
                T = a.Descricao?.Trim() ?? "",
                Cor = a.Categoria?.CorHex is { Length: > 0 } cor ? cor : "#64748B"
            }).ToList(),
            Siga = new SigaCc { Tip = mensal.SigaTipificacao, Est = mensal.SigaEstado, Pw = mensal.SigaPasswords, Ut = mensal.SigaUtilizadores },

            Parque = new ParqueCc
            {
                Total = resumo.TotalEquipamentoGeral,
                Computadores = resumo.TotalComputadores,
                Secretaria = resumo.TotalComputadoresSecretaria,
                Portateis = resumo.TotalPortateis,
                Projetores = Conta("Projetor"),
                Monitores = Conta("Monitor"),
                Impressoras = resumo.TotalImpressoras,
                Ap = resumo.TotalAccessPoints,
                Switches = resumo.TotalSwitches
            },
            Discos = new DiscosCc { Hdd = discos.Hdd, Ssd = discos.Ssd, Nvme = discos.Nvme },
            Obso = obso,
            Recolhidos = resumo.TotalComputadoresRecolhidos,
            Aguardam = resumo.TotalComputadoresAguardamEntrega,
            KmMes = Math.Round(mensal.KmEstimados),
            KmAno = Math.Round(mensal.KmEstimadosAno),
            DiasMes = mensal.DiasNoTerreno
        };

        d.PedidosNaoConcluidos = resumo.PedidosNaoConcluidos;
        d.AtividadesNaoConcluidas = resumo.AtividadesDisiaNaoConcluidas;
        // v16.44: "Pendentes — escola vs. DISIA" coerente com os números por cima no mesmo cartão.
        // Escola = pedidos não concluídos (antes só os "Pendente", deixando de fora os "Em
        // andamento"). DISIA = atividades por concluir + equipamento recolhido ainda por devolver
        // que NÃO tenha já uma atividade de reparação em curso — cada recolha abre uma atividade
        // DISIA, e antes a mesma reparação contava duas vezes (a recolha e a atividade).
        d.PendentesEscola = resumo.PedidosNaoConcluidos;
        d.PendentesAtividadesDisia = resumo.PendentesAtividadesDisia;
        var atividadesEmCurso = _db.AtividadesDisia.AsNoTracking()
            .Where(a => a.Estado == EstadoIntervencao.Pendente || a.Estado == EstadoIntervencao.EmProgresso || a.Estado == EstadoIntervencao.EmEspera)
            .Select(a => a.Id).ToHashSet();
        d.PendentesDisia = _db.EquipamentosRecolhidos.AsNoTracking()
            .Where(r => r.DataEntrega == null)
            .Select(r => r.AtividadeDisiaId).ToList()
            .Count(id => id == null || !atividadesEmCurso.Contains(id.Value));
        d.Obsoletos = obso.Obsoleto;
        d.TopEscolaSempre = new EscolaCc { N = resumo.EscolaMaisIntervencionada ?? "—", V = resumo.EscolaMaisIntervencionadaTotal };
        d.TopAgrupamentoSempre = new EscolaCc { N = resumo.AgrupamentoMaisIntervencionado ?? "—", V = resumo.AgrupamentoMaisIntervencionadoTotal };
        d.CatAgrAno = new CategoriasAgrupamentoCc
        {
            Agr = resumo.AgrupamentosAbreviaturasAno,
            Series = resumo.IntervencoesPorCategoriaEAgrupamentoAno.Select(x => new SerieCc { N = x.Categoria, Cor = x.Cor, V = x.Totais }).ToList()
        };
        d.CatAgrMes = new CategoriasAgrupamentoCc
        {
            Agr = resumo.AgrupamentosAbreviaturasMes,
            Series = resumo.IntervencoesPorCategoriaEAgrupamentoMes.Select(x => new SerieCc { N = x.Categoria, Cor = x.Cor, V = x.Totais }).ToList()
        };

        if (mensal.ResumoPedidos is { } p)
        {
            d.Ped = new PedidosCc
            {
                Inicio = p.EmAbertoInicio,
                Rec = p.Recebidos,
                Concl = p.ConcluidosNoMes,
                Fim = p.EmAbertoFim,
                TmMes = p.TempoMedioMes,
                TmConcl = p.TempoMedioConcluidosNoMes,
                Mediana = p.TempoMedianoConcluidosNoMes,
                TmAnt = p.TempoMedioMesAnterior,
                TmAno = p.TempoMedioAno,
                Pct7 = p.ConcluidosNoMes > 0 ? p.PctAte7Dias : null,
                AbertoPorMes = p.EmAbertoFimPorMes,
                Abertos = p.EmAberto
                    .OrderByDescending(x => x.Dias)
                    .Select(x => new PedidoCc { D = x.DataPedido.ToString("dd/MM/yy"), E = x.Escola, Est = x.Estado, Cor = x.CorEstado, Dias = x.Dias, R = x.Razao })
                    .ToList(),
                Idade = p.EmAbertoPorIdade.Select(i => new ItemCor { N = i.Nome, V = i.Valor }).ToList()
            };
        }

        return d;
    }
}
