using LeiriaDISIA.Data;
using LeiriaDISIA.Models;
using Microsoft.EntityFrameworkCore;

namespace LeiriaDISIA.Services.RelatorioDiscos;

/// <summary>
/// Recolhe e agrega os dados do relatório de discos (HDD vs SSD/NVMe) — ver
/// <see cref="RelatorioDiscosDados"/>. A leitura da base de dados (<see cref="Recolher"/>) está
/// separada da agregação (<see cref="Montar"/>), que só trabalha sobre a lista de equipamentos.
/// </summary>
public class RelatorioDiscosColetor
{
    private readonly AppDbContext _db;

    public RelatorioDiscosColetor(AppDbContext db) => _db = db;

    public const string NomeHdd = TecnologiaDisco.Hdd;
    public const string NomeSsd = TecnologiaDisco.Ssd;
    public const string NomeNvme = TecnologiaDisco.Nvme;

    public RelatorioDiscosDados Recolher(string autor, string divisao, string telefone, string email)
    {
        var computadores = _db.Equipamentos.AsNoTracking()
            .Include(e => e.Escola).ThenInclude(s => s!.Agrupamento)
            .Where(e => e.Estado != EstadosEquipamento.Abatido)
            .ToList()
            .Where(e => EhComputador(e.Tipo))
            .ToList();

        var dados = Montar(computadores, DateTime.Today);
        dados.Autor = autor;
        dados.Divisao = divisao;
        dados.Telefone = telefone;
        dados.Email = email;
        return dados;
    }

    /// <summary>Agrega a lista de computadores (com Escola e Agrupamento carregados).</summary>
    public static RelatorioDiscosDados Montar(IReadOnlyList<Equipamento> computadores, DateTime hoje)
    {
        var d = new RelatorioDiscosDados { DataGeracao = DateTime.Now };
        var lista = computadores.Select(e => new Registo(e, ClassificarDisco(e.TipoDisco), Idade(e, hoje))).ToList();

        d.Total = lista.Count;
        d.Hdd = lista.Count(r => r.Disco == NomeHdd);
        d.Ssd = lista.Count(r => r.Disco == NomeSsd);
        d.Nvme = lista.Count(r => r.Disco == NomeNvme);
        d.SemInformacao = lista.Count(r => r.Disco == null);

        d.EscolasComComputadores = lista.Where(r => r.E.EscolaId != null).Select(r => r.E.EscolaId).Distinct().Count();
        d.EscolasComHdd = lista.Where(r => r.E.EscolaId != null && r.Disco == NomeHdd).Select(r => r.E.EscolaId).Distinct().Count();
        d.AgrupamentosComHdd = lista.Where(r => r.Disco == NomeHdd && r.E.Escola?.AgrupamentoId != null)
            .Select(r => r.E.Escola!.AgrupamentoId).Distinct().Count();

        // ---- Distribuições ----
        d.PorTipo = Distribuir(lista, r => TipoComputador(r.E.Tipo), new[] { "Computador de Secretária", "Mini PC", "Portátil", "Servidor", "Outro" });
        d.PorMemoria = Distribuir(lista, r => FaixaMemoria(r.E.QuantidadeMemoriaGB), new[] { "Até 4 GB", "8 GB", "Mais de 8 GB", "Não indicada" });
        d.PorGeracaoMemoria = Distribuir(lista, r => GeracaoMemoria(r.E.TipoMemoria), new[] { "DDR2", "DDR3", "DDR4", "DDR5", "Não indicada" });
        d.PorIdade = Distribuir(lista, r => FaixaIdade(r.Idade), new[] { "Até 3 anos", "4 a 6 anos", "7 a 9 anos", "10 ou mais anos", "Sem data" });
        d.PorSistemaOperativo = Distribuir(lista, r => SistemaOperativo(r.E.SistemaOperativo), new[] { "Windows 11", "Windows 10", "Linux", "Outro", "Não indicado" });
        d.PorProcessador = Distribuir(lista, r => GamaProcessador(r.E), new[]
        {
            "Entrada (Celeron, Pentium)", "Média-baixa (Core i3, Ryzen 3)", "Média (Core i5, Ryzen 5, Ultra 5)",
            "Alta (Core i7, Ryzen 7)", "Outro / não indicado"
        });
        d.PorAgrupamento = lista
            .GroupBy(r => NomeAgrupamento(r.E))
            .Select(g => Linha(g.Key, g))
            .OrderByDescending(l => l.Hdd).ThenByDescending(l => l.PctHdd).ThenBy(l => l.Nome)
            .ToList();

        // ---- Perfis por tecnologia ----
        foreach (var tecnologia in new[] { NomeHdd, NomeSsd, NomeNvme })
        {
            var g = lista.Where(r => r.Disco == tecnologia).ToList();
            var comIdade = g.Where(r => r.Idade != null).ToList();
            var comRam = g.Where(r => r.E.QuantidadeMemoriaGB is > 0).ToList();
            var capacidades = g.Where(r => r.E.TamanhoDiscoGB is > 0).Select(r => r.E.TamanhoDiscoGB!.Value).OrderBy(v => v).ToList();
            d.Perfis.Add(new PerfilDisco
            {
                Tecnologia = tecnologia,
                Computadores = g.Count,
                IdadeMedia = comIdade.Count == 0 ? null : comIdade.Average(r => r.Idade!.Value),
                MemoriaMedia = comRam.Count == 0 ? null : comRam.Average(r => r.E.QuantidadeMemoriaGB!.Value),
                PctWindows11 = g.Count == 0 ? 0 : 100.0 * g.Count(r => SistemaOperativo(r.E.SistemaOperativo) == "Windows 11") / g.Count,
                PctAte4GB = comRam.Count == 0 ? 0 : 100.0 * comRam.Count(r => r.E.QuantidadeMemoriaGB <= 4) / comRam.Count,
                PctGamaEntrada = g.Count == 0 ? 0 : 100.0 * g.Count(r => GamaProcessador(r.E).StartsWith("Entrada")) / g.Count,
                CapacidadeMedianaGB = capacidades.Count == 0 ? null : capacidades[capacidades.Count / 2]
            });
        }

        // ---- Força da associação com "ter HDD" ----
        void Associar(string caracteristica, Func<Registo, string?> categoria)
        {
            var casos = lista.Where(r => r.Disco != null)
                .Select(r => (Cat: categoria(r), Hdd: r.Disco == NomeHdd))
                .Where(x => x.Cat != null)
                .ToList();
            var v = CramerV(casos.Select(x => (x.Cat!, x.Hdd)).ToList());
            if (v != null) d.Associacoes.Add(new Associacao { Caracteristica = caracteristica, V = v.Value, Casos = casos.Count });
        }
        Associar("Idade do equipamento", r => r.Idade == null ? null : FaixaIdade(r.Idade));
        Associar("Geração da memória", r => NuloSe(GeracaoMemoria(r.E.TipoMemoria), "Não indicada"));
        Associar("Sistema operativo", r => NuloSe(SistemaOperativo(r.E.SistemaOperativo), "Não indicado"));
        Associar("Quantidade de memória", r => NuloSe(FaixaMemoria(r.E.QuantidadeMemoriaGB), "Não indicada"));
        Associar("Gama do processador", r => NuloSe(GamaProcessador(r.E), "Outro / não indicado"));
        Associar("Tipo de computador", r => TipoComputador(r.E.Tipo));
        d.Associacoes = d.Associacoes.OrderByDescending(a => a.V).ToList();

        // ---- Dispersão ano × RAM ----
        d.Pontos = lista
            .Where(r => r.Disco != null && r.E.DataAquisicao != null && r.E.QuantidadeMemoriaGB is > 0 && r.E.DataAquisicao.Value.Year >= 2000)
            .Select(r => new PontoDispersao
            {
                Ano = r.E.DataAquisicao!.Value.Year + (r.E.DataAquisicao.Value.DayOfYear - 1) / 366.0,
                MemoriaGB = r.E.QuantidadeMemoriaGB!.Value,
                Disco = r.Disco!
            })
            .ToList();

        // ---- Escolas com HDD ----
        d.EscolasHdd = lista.Where(r => r.E.EscolaId != null)
            .GroupBy(r => r.E.EscolaId)
            .Where(g => g.Any(r => r.Disco == NomeHdd))
            .Select(g => new EscolaHdd
            {
                Escola = LimparNome(g.First().E.Escola?.Nome),
                Agrupamento = NomeAgrupamento(g.First().E),
                Hdd = g.Count(r => r.Disco == NomeHdd),
                Computadores = g.Count()
            })
            .OrderByDescending(e => e.Hdd).ThenByDescending(e => (double)e.Hdd / e.Computadores).ThenBy(e => e.Escola)
            .ToList();

        // ---- Computadores com HDD e ação recomendada ----
        d.ComputadoresHdd = lista.Where(r => r.Disco == NomeHdd)
            .Select(r =>
            {
                var (acao, motivo) = Recomendar(r.E, r.Idade);
                return new ComputadorHdd
                {
                    Agrupamento = NomeAgrupamento(r.E),
                    Escola = r.E.Escola != null ? LimparNome(r.E.Escola.Nome) : (string.IsNullOrWhiteSpace(r.E.LocalNaoEscolar) ? "—" : r.E.LocalNaoEscolar!.Trim()),
                    Tipo = TipoComputador(r.E.Tipo),
                    MarcaModelo = string.Join(" ", new[] { r.E.Marca, r.E.Modelo }.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s!.Trim())),
                    Inventario = r.E.NumeroInventario?.Trim() ?? "",
                    NumeroSerie = r.E.NumeroSerie?.Trim() ?? "",
                    Processador = DescreverProcessador(r.E.Processador, r.E.FamiliaProcessador),
                    Memoria = r.E.QuantidadeMemoriaGB is > 0
                        ? $"{r.E.QuantidadeMemoriaGB} GB{(string.IsNullOrWhiteSpace(r.E.TipoMemoria) ? "" : " " + r.E.TipoMemoria!.Trim())}"
                        : string.IsNullOrWhiteSpace(r.E.TipoMemoria) ? "—" : $"? GB {r.E.TipoMemoria!.Trim()}",
                    Disco = r.E.TamanhoDiscoGB is > 0 ? $"{r.E.TamanhoDiscoGB} GB" : "—",
                    Idade = r.Idade,
                    SistemaOperativo = r.E.SistemaOperativo?.Trim() ?? "",
                    Acao = acao,
                    Motivo = motivo
                };
            })
            .OrderBy(c => c.Acao).ThenBy(c => c.Agrupamento).ThenBy(c => c.Escola).ThenBy(c => c.MarcaModelo)
            .ToList();

        d.RapidosComPoucaMemoria = lista.Count(r => (r.Disco == NomeSsd || r.Disco == NomeNvme) && r.E.QuantidadeMemoriaGB is > 0 and <= 4);
        return d;
    }

    // =========================================================================================
    // Regras
    // =========================================================================================

    /// <summary>
    /// Ação recomendada para um computador com HDD:
    ///  • Substituição — memória DDR2 ou abaixo de 4 GB (ou não indicada), ou 10 ou mais anos: o
    ///    resto do equipamento já não acompanha um SSD;
    ///  • SSD + memória — 4 GB de RAM: o SSD resolve a lentidão do disco, mas 4 GB já não chegam
    ///    para um Windows atual;
    ///  • SSD — 8 GB ou mais: só o disco está a limitar o equipamento.
    /// </summary>
    public static (AcaoRecomendada Acao, string Motivo) Recomendar(Equipamento e, double? idade)
    {
        var ram = e.QuantidadeMemoriaGB is > 0 ? e.QuantidadeMemoriaGB : null;
        var geracao = GeracaoMemoria(e.TipoMemoria);

        if (geracao == "DDR2") return (AcaoRecomendada.Substituicao, "Memória DDR2 (geração antiga)");
        if (ram == null) return (AcaoRecomendada.Substituicao, "Memória não indicada — confirmar no local");
        if (ram < 4) return (AcaoRecomendada.Substituicao, $"Apenas {ram} GB de memória");
        if (idade is >= 10) return (AcaoRecomendada.Substituicao, $"{Math.Floor(idade.Value):0} anos de utilização");
        if (ram <= 4) return (AcaoRecomendada.UpgradeSsdMemoria, "SSD e memória para 8 GB");
        return (AcaoRecomendada.UpgradeSsd, $"{ram} GB de memória — basta o SSD");
    }

    public static string? ClassificarDisco(string? tipoDisco)
    {
        if (string.IsNullOrWhiteSpace(tipoDisco)) return null;
        if (tipoDisco.Contains("NVMe", StringComparison.OrdinalIgnoreCase) || tipoDisco.Contains("M.2", StringComparison.OrdinalIgnoreCase)) return NomeNvme;
        if (tipoDisco.Contains("SSD", StringComparison.OrdinalIgnoreCase)) return NomeSsd;
        if (tipoDisco.Contains("HDD", StringComparison.OrdinalIgnoreCase) || tipoDisco.Contains("mecân", StringComparison.OrdinalIgnoreCase)) return NomeHdd;
        return null;
    }

    public static bool EhComputador(string? tipo) =>
        tipo != null && (
            tipo.Contains("Computador", StringComparison.OrdinalIgnoreCase) ||
            tipo.Contains("Portátil", StringComparison.OrdinalIgnoreCase) ||
            tipo.Contains("Mini PC", StringComparison.OrdinalIgnoreCase) ||
            tipo.Contains("Servidor", StringComparison.OrdinalIgnoreCase));

    private static string TipoComputador(string? tipo) =>
        tipo == null ? "Outro"
        : tipo.Contains("Portátil", StringComparison.OrdinalIgnoreCase) ? "Portátil"
        : tipo.Contains("Mini PC", StringComparison.OrdinalIgnoreCase) ? "Mini PC"
        : tipo.Contains("Servidor", StringComparison.OrdinalIgnoreCase) ? "Servidor"
        : tipo.Contains("Computador", StringComparison.OrdinalIgnoreCase) ? "Computador de Secretária"
        : "Outro";

    private static string FaixaMemoria(int? gb) => gb switch
    {
        null or <= 0 => "Não indicada",
        <= 4 => "Até 4 GB",
        <= 8 => "8 GB",
        _ => "Mais de 8 GB"
    };

    private static string GeracaoMemoria(string? tipo)
    {
        var t = (tipo ?? "").Replace(" ", "").ToUpperInvariant();
        foreach (var g in new[] { "DDR5", "DDR4", "DDR3", "DDR2" })
            if (t.Contains(g)) return g;
        return "Não indicada";
    }

    private static string FaixaIdade(double? idade) => idade switch
    {
        null => "Sem data",
        < 4 => "Até 3 anos",
        < 7 => "4 a 6 anos",
        < 10 => "7 a 9 anos",
        _ => "10 ou mais anos"
    };

    private static string SistemaOperativo(string? so)
    {
        if (string.IsNullOrWhiteSpace(so)) return "Não indicado";
        if (so.Contains("11")) return "Windows 11";
        if (so.Contains("10")) return "Windows 10";
        if (so.Contains("Linux", StringComparison.OrdinalIgnoreCase) || so.Contains("Ubuntu", StringComparison.OrdinalIgnoreCase)
            || so.Contains("Mint", StringComparison.OrdinalIgnoreCase)) return "Linux";
        return "Outro";
    }

    private static string GamaProcessador(Equipamento e)
    {
        var t = $"{e.Processador} {e.FamiliaProcessador}".Replace(" ", "").Replace("-", "").ToLowerInvariant();
        if (t.Length == 0) return "Outro / não indicado";
        if (t.Contains("celeron") || t.Contains("pentium") || t.Contains("atom")) return "Entrada (Celeron, Pentium)";
        if (t.Contains("i7") || t.Contains("i9") || t.Contains("ryzen7") || t.Contains("ryzen9") || t.Contains("ultra7") || t.Contains("ultra9"))
            return "Alta (Core i7, Ryzen 7)";
        if (t.Contains("i5") || t.Contains("ryzen5") || t.Contains("ultra5") || t.Contains("core5")) return "Média (Core i5, Ryzen 5, Ultra 5)";
        if (t.Contains("i3") || t.Contains("ryzen3") || t.Contains("core3")) return "Média-baixa (Core i3, Ryzen 3)";
        return "Outro / não indicado";
    }

    private static double? Idade(Equipamento e, DateTime hoje)
    {
        if (e.DataAquisicao is not { } data || data.Year < 1990 || data > hoje) return null;
        return (hoje - data).TotalDays / 365.25;
    }

    private static string NomeAgrupamento(Equipamento e)
    {
        var a = e.Escola?.Agrupamento;
        if (a != null) return !string.IsNullOrWhiteSpace(a.Abreviatura) ? a.Abreviatura!.Trim() : a.Nome.Trim();
        return e.Escola != null ? "Sem agrupamento" : "Fora das escolas";
    }

    /// <summary>Remove vírgulas/pontos soltos no fim e espaços duplicados ("Escola de X," → "Escola de X").</summary>
    private static string LimparNome(string? nome)
    {
        if (string.IsNullOrWhiteSpace(nome)) return "—";
        var limpo = string.Join(" ", nome.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return limpo.TrimEnd(',', '.', ';', ' ');
    }

    /// <summary>"Intel Core i3" + "I3-4150" → "Intel Core i3-4150" (sem repetir o modelo).</summary>
    private static string DescreverProcessador(string? processador, string? familia)
    {
        var p = processador?.Trim() ?? "";
        var f = familia?.Trim() ?? "";
        if (f.Length == 0) return p;
        if (p.Length == 0) return f;
        var ultima = p.Split(' ').Last();
        if (f.StartsWith(ultima, StringComparison.OrdinalIgnoreCase))
            return p[..^ultima.Length] + ultima + f[ultima.Length..];
        return $"{p} {f}";
    }

    private static string? NuloSe(string valor, string nulo) => valor == nulo ? null : valor;

    private static List<LinhaDiscos> Distribuir(List<Registo> lista, Func<Registo, string> chave, string[] ordem) =>
        ordem.Select(nome => Linha(nome, lista.Where(r => chave(r) == nome)))
            .Where(l => l.Total > 0)
            .ToList();

    private static LinhaDiscos Linha(string nome, IEnumerable<Registo> registos)
    {
        var g = registos.ToList();
        return new LinhaDiscos
        {
            Nome = nome,
            Hdd = g.Count(r => r.Disco == NomeHdd),
            Ssd = g.Count(r => r.Disco == NomeSsd),
            Nvme = g.Count(r => r.Disco == NomeNvme),
            SemInformacao = g.Count(r => r.Disco == null)
        };
    }

    /// <summary>V de Cramér numa tabela 2 × k (HDD / não HDD × categorias). Null se não houver
    /// variação suficiente (menos de 2 categorias ou todos com a mesma tecnologia).</summary>
    public static double? CramerV(IReadOnlyList<(string Categoria, bool Hdd)> casos)
    {
        var n = casos.Count;
        if (n < 5) return null;
        var categorias = casos.GroupBy(c => c.Categoria).Select(g => (Total: g.Count(), Hdd: g.Count(c => c.Hdd))).ToList();
        if (categorias.Count < 2) return null;
        var totalHdd = casos.Count(c => c.Hdd);
        if (totalHdd == 0 || totalHdd == n) return null;

        double chi2 = 0;
        foreach (var c in categorias)
        {
            foreach (var (observado, totalLinha) in new[] { (c.Hdd, totalHdd), (c.Total - c.Hdd, n - totalHdd) })
            {
                var esperado = (double)c.Total * totalLinha / n;
                if (esperado > 0) chi2 += Math.Pow(observado - esperado, 2) / esperado;
            }
        }
        return Math.Sqrt(chi2 / n);
    }

    private sealed record Registo(Equipamento E, string? Disco, double? Idade);
}
