using System.Globalization;

namespace LeiriaDISIA.Services.RelatorioAnual;

/// <summary>Gráficos adicionais usados pelo Relatório Mensal: mapa do concelho, calendário do mês,
/// linha acumulada e seta de variação. Mesmas regras do resto da classe (números do SVG sempre
/// com <see cref="F"/>).</summary>
internal static partial class GraficosSvg
{
    /// <summary>Uma freguesia a desenhar no mapa: contorno (pares longitude/latitude), rótulo e valor.</summary>
    public sealed record FreguesiaMapa(string Rotulo, double[] LonLat, int Valor);

    /// <summary>Uma escola no mapa: posição e nº de intervenções (0 = só um ponto discreto).</summary>
    public sealed record PontoMapa(double Lon, double Lat, int Valor);

    /// <summary>
    /// Mapa coroplético do concelho: cada freguesia pintada com intensidade proporcional ao seu
    /// valor, escolas como pontos (cinzentos sem intervenções; círculos com tamanho proporcional
    /// ao nº de intervenções), rótulos das freguesias, indicação do Norte e escala gráfica.
    /// Projeção equirretangular local (longitude × cos(latitude média)), suficiente à escala de
    /// um concelho.
    /// </summary>
    public static string MapaConcelho(double largura, double altura, IReadOnlyList<FreguesiaMapa> freguesias,
        IReadOnlyList<PontoMapa> pontos, string corBase, string corPontos, bool mostrarRotulos = true, string? rotuloLegenda = null)
    {
        var sb = Inicio(largura, altura);
        var todos = freguesias.SelectMany(f => Pares(f.LonLat)).ToList();
        if (todos.Count == 0) { sb.Append("</svg>"); return sb.ToString(); }

        var lonMin = todos.Min(p => p.Lon); var lonMax = todos.Max(p => p.Lon);
        var latMin = todos.Min(p => p.Lat); var latMax = todos.Max(p => p.Lat);
        var k = Math.Cos((latMin + latMax) / 2 * Math.PI / 180);
        var largGeo = (lonMax - lonMin) * k; var altGeo = latMax - latMin;
        const double margem = 8;
        var escala = Math.Min((largura - 2 * margem) / largGeo, (altura - 2 * margem - 14) / altGeo);
        var ox = (largura - largGeo * escala) / 2; var oy = margem + 4 + (altura - 2 * margem - 14 - altGeo * escala) / 2;
        double X(double lon) => ox + (lon - lonMin) * k * escala;
        double Y(double lat) => oy + (latMax - lat) * escala;

        var max = Math.Max(1, freguesias.Select(f => f.Valor).DefaultIfEmpty(0).Max());

        // sombra suave do concelho (deslocada) para dar profundidade
        foreach (var f in freguesias)
        {
            var pts = string.Join(" ", Pares(f.LonLat).Select(p => $"{F(X(p.Lon) + 2.5)},{F(Y(p.Lat) + 3)}"));
            sb.Append($"<polygon points=\"{pts}\" fill=\"#0F2A44\" fill-opacity=\"0.07\" />");
        }
        foreach (var f in freguesias)
        {
            var pts = string.Join(" ", Pares(f.LonLat).Select(p => $"{F(X(p.Lon))},{F(Y(p.Lat))}"));
            var intensidade = f.Valor == 0 ? 0 : 0.18 + 0.72 * f.Valor / max;
            sb.Append($"<polygon points=\"{pts}\" fill=\"#F1F5F9\" stroke=\"#FFFFFF\" stroke-width=\"1.4\" stroke-linejoin=\"round\" />");
            if (f.Valor > 0)
                sb.Append($"<polygon points=\"{pts}\" fill=\"{corBase}\" fill-opacity=\"{F(intensidade)}\" stroke=\"#FFFFFF\" stroke-width=\"1.4\" stroke-linejoin=\"round\" />");
        }

        // escolas sem intervenções (pontos discretos), depois as com intervenções por cima
        foreach (var p in pontos.Where(p => p.Valor == 0))
            sb.Append($"<circle cx=\"{F(X(p.Lon))}\" cy=\"{F(Y(p.Lat))}\" r=\"1.5\" fill=\"#64748B\" fill-opacity=\"0.55\" />");
        foreach (var p in pontos.Where(p => p.Valor > 0).OrderByDescending(p => p.Valor))
        {
            var r = 2.8 + 1.9 * Math.Sqrt(p.Valor);
            sb.Append($"<circle cx=\"{F(X(p.Lon))}\" cy=\"{F(Y(p.Lat))}\" r=\"{F(r)}\" fill=\"{corPontos}\" fill-opacity=\"0.88\" stroke=\"#FFFFFF\" stroke-width=\"0.9\" />");
            if (r >= 6.2)
                Texto(sb, X(p.Lon), Y(p.Lat) + 2.4, N(p.Valor), Math.Min(7.5, r * 0.95), "#FFFFFF", negrito: true);
        }

        if (mostrarRotulos)
        {
            foreach (var f in freguesias)
            {
                var (cx, cy) = Centroide(Pares(f.LonLat).Select(p => (X(p.Lon), Y(p.Lat))).ToList());
                var escuro = f.Valor > 0 && 0.18 + 0.72 * f.Valor / max > 0.55;
                var linhas = DividirRotulo(f.Rotulo, 15);
                for (var i = 0; i < linhas.Count; i++)
                    Texto(sb, cx, cy - (linhas.Count - 1) * 3.6 + i * 7.2 - 6, linhas[i], 5.6, escuro ? "#FFFFFF" : "#334155", negrito: true);
            }
        }

        // Norte e escala (5 km)
        var nx = largura - margem - 8; var ny = margem + 6;
        sb.Append($"<polygon points=\"{F(nx)},{F(ny)} {F(nx - 4)},{F(ny + 11)} {F(nx)},{F(ny + 8)} {F(nx + 4)},{F(ny + 11)}\" fill=\"#0F2A44\" />");
        Texto(sb, nx, ny + 20, "N", 7, "#0F2A44", negrito: true);
        var kmPorGrauLat = 111.32;
        var px5 = 5 / kmPorGrauLat * escala;
        var sx = margem; var sy = altura - margem;
        sb.Append($"<rect x=\"{F(sx)}\" y=\"{F(sy - 3)}\" width=\"{F(px5 / 2)}\" height=\"3\" fill=\"#0F2A44\" />");
        sb.Append($"<rect x=\"{F(sx + px5 / 2)}\" y=\"{F(sy - 3)}\" width=\"{F(px5 / 2)}\" height=\"3\" fill=\"#FFFFFF\" stroke=\"#0F2A44\" stroke-width=\"0.6\" />");
        Texto(sb, sx, sy - 6, "0", 6, CorTextoSuave, "start");
        Texto(sb, sx + px5, sy - 6, "5 km", 6, CorTextoSuave, "middle");

        if (rotuloLegenda != null)
        {
            // legenda: gradiente de intensidade + círculo de escola
            var lx = largura - margem - 112; var ly = altura - margem - 10;
            for (var i = 0; i < 5; i++)
                sb.Append($"<rect x=\"{F(lx + i * 14)}\" y=\"{F(ly)}\" width=\"14\" height=\"7\" fill=\"{corBase}\" fill-opacity=\"{F(0.18 + 0.72 * i / 4)}\" />");
            Texto(sb, lx, ly - 3, rotuloLegenda, 6, CorTextoSuave, "start");
            sb.Append($"<circle cx=\"{F(lx + 84)}\" cy=\"{F(ly + 3.5)}\" r=\"4\" fill=\"{corPontos}\" />");
            Texto(sb, lx + 91, ly + 6, "escola", 6, CorTextoSuave, "start");
        }

        sb.Append("</svg>");
        return sb.ToString();
    }

    /// <summary>Índice da freguesia que contém o ponto (ou -1), por "ray casting".</summary>
    public static int FreguesiaDoPonto(IReadOnlyList<double[]> contornos, double lon, double lat)
    {
        for (var f = 0; f < contornos.Count; f++)
        {
            var c = contornos[f];
            var dentro = false;
            for (int i = 0, j = c.Length / 2 - 1; i < c.Length / 2; j = i++)
            {
                double xi = c[2 * i], yi = c[2 * i + 1], xj = c[2 * j], yj = c[2 * j + 1];
                if ((yi > lat) != (yj > lat) && lon < (xj - xi) * (lat - yi) / (yj - yi) + xi) dentro = !dentro;
            }
            if (dentro) return f;
        }
        return -1;
    }

    private static IEnumerable<(double Lon, double Lat)> Pares(double[] v)
    {
        for (var i = 0; i + 1 < v.Length; i += 2) yield return (v[i], v[i + 1]);
    }

    private static (double X, double Y) Centroide(IReadOnlyList<(double X, double Y)> p)
    {
        double a = 0, cx = 0, cy = 0;
        for (int i = 0, j = p.Count - 1; i < p.Count; j = i++)
        {
            var cr = p[j].X * p[i].Y - p[i].X * p[j].Y;
            a += cr; cx += (p[j].X + p[i].X) * cr; cy += (p[j].Y + p[i].Y) * cr;
        }
        if (Math.Abs(a) < 1e-9) return (p.Average(q => q.X), p.Average(q => q.Y));
        return (cx / (3 * a), cy / (3 * a));
    }

    private static List<string> DividirRotulo(string texto, int max)
    {
        if (texto.Length <= max) return new List<string> { texto };
        var palavras = texto.Split(' ');
        var linhas = new List<string>();
        var atual = "";
        foreach (var p in palavras)
        {
            if (atual.Length > 0 && atual.Length + 1 + p.Length > max) { linhas.Add(atual); atual = p; }
            else atual = atual.Length == 0 ? p : atual + " " + p;
        }
        if (atual.Length > 0) linhas.Add(atual);
        return linhas;
    }

    /// <summary>
    /// Calendário do mês (segunda a domingo): cada dia com intensidade proporcional ao nº de
    /// intervenções (número grande) e, se houver, um pequeno marcador com o nº de atividades da
    /// DISIA. Fins de semana a cinzento-claro.
    /// </summary>
    public static string CalendarioMes(double largura, int ano, int mes, IReadOnlyList<int> valores, IReadOnlyList<int>? secundarios,
        string corBase, string corSecundaria)
    {
        var primeiro = new DateTime(ano, mes, 1);
        var dias = DateTime.DaysInMonth(ano, mes);
        var deslocamento = ((int)primeiro.DayOfWeek + 6) % 7; // segunda = 0
        var semanas = (deslocamento + dias + 6) / 7;
        const double cabecalho = 16, espaco = 4;
        var lc = (largura - 6 * espaco) / 7;
        var hc = Math.Min(lc * 0.62, 40);
        var altura = cabecalho + semanas * (hc + espaco);
        var sb = Inicio(largura, altura);
        var max = Math.Max(1, valores.DefaultIfEmpty(0).Max());
        string[] nomes = { "Seg", "Ter", "Qua", "Qui", "Sex", "Sáb", "Dom" };
        for (var c = 0; c < 7; c++)
            Texto(sb, c * (lc + espaco) + lc / 2, 10, nomes[c], 7, c >= 5 ? "#94A3B8" : CorTextoSuave, negrito: true);

        for (var d = 1; d <= dias; d++)
        {
            var pos = deslocamento + d - 1;
            var col = pos % 7; var lin = pos / 7;
            var x = col * (lc + espaco); var y = cabecalho + lin * (hc + espaco);
            var v = d - 1 < valores.Count ? valores[d - 1] : 0;
            var s2 = secundarios != null && d - 1 < secundarios.Count ? secundarios[d - 1] : 0;
            var fimDeSemana = col >= 5;
            var intensidade = v == 0 ? 0 : 0.25 + 0.75 * v / max;
            var fundo = v > 0 ? corBase : fimDeSemana ? "#F1F5F9" : "#F8FAFC";
            sb.Append($"<rect x=\"{F(x)}\" y=\"{F(y)}\" width=\"{F(lc)}\" height=\"{F(hc)}\" rx=\"4\" fill=\"{fundo}\" fill-opacity=\"{F(v > 0 ? intensidade : 1)}\" stroke=\"{(v > 0 ? "none" : "#E2E8F0")}\" stroke-width=\"0.6\" />");
            var escuro = intensidade > 0.55;
            Texto(sb, x + 4, y + 9, d.ToString(CultureInfo.InvariantCulture), 6.5, escuro ? "#FFFFFF" : (fimDeSemana ? "#94A3B8" : CorTextoSuave), "start", negrito: true);
            if (v > 0)
                Texto(sb, x + lc / 2, y + hc / 2 + 6, N(v), Math.Min(13, hc * 0.38), escuro ? "#FFFFFF" : "#0F2A44", negrito: true);
            if (s2 > 0)
            {
                var bx = x + lc - 9; var by = y + 7;
                sb.Append($"<circle cx=\"{F(bx)}\" cy=\"{F(by)}\" r=\"5\" fill=\"{corSecundaria}\" stroke=\"#FFFFFF\" stroke-width=\"0.8\" />");
                Texto(sb, bx, by + 2.3, N(s2), 6, "#FFFFFF", negrito: true);
            }
        }
        sb.Append("</svg>");
        return sb.ToString();
    }

    public static float AlturaCalendario(double largura, int ano, int mes)
    {
        var dias = DateTime.DaysInMonth(ano, mes);
        var deslocamento = ((int)new DateTime(ano, mes, 1).DayOfWeek + 6) % 7;
        var semanas = (deslocamento + dias + 6) / 7;
        var lc = (largura - 6 * 4) / 7;
        var hc = Math.Min(lc * 0.62, 40);
        return (float)(16 + semanas * (hc + 4));
    }

    /// <summary>
    /// Linha acumulada (ex.: intervenções acumuladas ao longo do ano) com área sombreada,
    /// marcadores, valor final destacado e, opcionalmente, uma linha de referência (ex.: ano
    /// anterior). Só desenha até <paramref name="ultimoIndice"/> (meses ainda por acontecer ficam vazios).
    /// </summary>
    public static string LinhaAcumulada(double largura, double altura, IReadOnlyList<string> rotulos, IReadOnlyList<int> valores,
        int ultimoIndice, string cor, string rotuloFinal)
    {
        var sb = Inicio(largura, altura);
        const double margemEsq = 34, margemDir = 14, margemTopo = 18, margemBase = 22;
        var yBase = altura - margemBase;
        var acumulado = new List<int>();
        var soma = 0;
        for (var i = 0; i <= Math.Min(ultimoIndice, valores.Count - 1); i++) { soma += valores[i]; acumulado.Add(soma); }
        var (max, passo) = Escala(Math.Max(1, soma));
        GrelhaY(sb, margemEsq, largura - margemDir, margemTopo, yBase, max, passo);
        var slot = (largura - margemEsq - margemDir) / Math.Max(1, rotulos.Count);
        double Px(int i) => margemEsq + slot * i + slot / 2;
        double Py(double v) => yBase - (yBase - margemTopo) * v / max;
        for (var i = 0; i < rotulos.Count; i++)
            Texto(sb, Px(i), yBase + 13, rotulos[i], 7.2, i <= ultimoIndice ? CorTextoSuave : "#CBD5E1");

        if (acumulado.Count > 0)
        {
            sb.Append($"<defs><linearGradient id=\"ga\" x1=\"0\" y1=\"0\" x2=\"0\" y2=\"1\"><stop offset=\"0\" stop-color=\"{cor}\" stop-opacity=\"0.35\" /><stop offset=\"1\" stop-color=\"{cor}\" stop-opacity=\"0.02\" /></linearGradient></defs>");
            var linha = string.Join(" ", acumulado.Select((v, i) => $"{F(Px(i))},{F(Py(v))}"));
            sb.Append($"<polygon points=\"{F(Px(0))},{F(yBase)} {linha} {F(Px(acumulado.Count - 1))},{F(yBase)}\" fill=\"url(#ga)\" />");
            sb.Append($"<polyline points=\"{linha}\" fill=\"none\" stroke=\"{cor}\" stroke-width=\"2.2\" stroke-linejoin=\"round\" stroke-linecap=\"round\" />");
            for (var i = 0; i < acumulado.Count; i++)
                sb.Append($"<circle cx=\"{F(Px(i))}\" cy=\"{F(Py(acumulado[i]))}\" r=\"{(i == acumulado.Count - 1 ? "4" : "2.4")}\" fill=\"{(i == acumulado.Count - 1 ? cor : "#FFFFFF")}\" stroke=\"{cor}\" stroke-width=\"1.4\" />");
            var ix = Px(acumulado.Count - 1); var iy = Py(acumulado[^1]);
            var anc = acumulado.Count > rotulos.Count * 0.75 ? "end" : "start";
            Texto(sb, ix + (anc == "end" ? -8 : 8), iy - 6, $"{N(acumulado[^1])} {rotuloFinal}", 8, "#0F2A44", anc, negrito: true);
        }
        sb.Append("</svg>");
        return sb.ToString();
    }

    /// <summary>Pequena seta (para cima/baixo) ou traço (sem variação), para cartões e tabelas.</summary>
    public static string SetaVariacao(double tamanho, int sentido, string cor)
    {
        var sb = Inicio(tamanho, tamanho);
        var c = tamanho / 2;
        if (sentido > 0)
            sb.Append($"<polygon points=\"{F(c)},{F(tamanho * 0.15)} {F(tamanho * 0.88)},{F(tamanho * 0.8)} {F(tamanho * 0.12)},{F(tamanho * 0.8)}\" fill=\"{cor}\" />");
        else if (sentido < 0)
            sb.Append($"<polygon points=\"{F(c)},{F(tamanho * 0.85)} {F(tamanho * 0.88)},{F(tamanho * 0.2)} {F(tamanho * 0.12)},{F(tamanho * 0.2)}\" fill=\"{cor}\" />");
        else
            sb.Append($"<rect x=\"{F(tamanho * 0.15)}\" y=\"{F(c - 1.2)}\" width=\"{F(tamanho * 0.7)}\" height=\"2.4\" rx=\"1\" fill=\"{cor}\" />");
        sb.Append("</svg>");
        return sb.ToString();
    }
    /// <summary>
    /// Gráfico em cascata (ex.: fluxo de pedidos no mês): a primeira e a última barra partem do
    /// zero (saldo inicial e final); as do meio "flutuam", somando (+) ou subtraindo (−) ao saldo,
    /// ligadas por traços horizontais. Cada passo: rótulo, valor (positivo soma, negativo subtrai),
    /// cor e se é um total (barra a partir do zero).
    /// </summary>
    public static string Cascata(double largura, double altura, IReadOnlyList<(string Rotulo, int Valor, string Cor, bool Total)> passos)
    {
        var sb = Inicio(largura, altura);
        const double margemEsq = 30, margemDir = 8, margemTopo = 18, margemBase = 30;
        var yBase = altura - margemBase;
        var saldos = new List<(double De, double Ate)>();
        double saldo = 0, maximo = 0;
        foreach (var p in passos)
        {
            if (p.Total) { saldos.Add((0, p.Valor)); saldo = p.Valor; }
            else { var novo = saldo + p.Valor; saldos.Add((saldo, novo)); saldo = novo; }
            maximo = Math.Max(maximo, Math.Max(saldos[^1].De, saldos[^1].Ate));
        }
        var (max, passo) = Escala(Math.Max(1, maximo));
        GrelhaY(sb, margemEsq, largura - margemDir, margemTopo, yBase, max, passo);
        var slot = (largura - margemEsq - margemDir) / Math.Max(1, passos.Count);
        var lb = Math.Min(54, slot * 0.56);
        double Y(double v) => yBase - (yBase - margemTopo) * v / max;
        for (var i = 0; i < passos.Count; i++)
        {
            var (de, ate) = saldos[i];
            var x = margemEsq + slot * i + (slot - lb) / 2;
            var topo = Y(Math.Max(de, ate)); var fundo = Y(Math.Min(de, ate));
            var h = Math.Max(fundo - topo, passos[i].Valor != 0 ? 1.5 : 0);
            if (h > 0)
                sb.Append($"<rect x=\"{F(x)}\" y=\"{F(topo)}\" width=\"{F(lb)}\" height=\"{F(h)}\" rx=\"3\" fill=\"{passos[i].Cor}\" />");
            var sinal = passos[i].Total ? "" : passos[i].Valor > 0 ? "+" : passos[i].Valor < 0 ? "−" : "";
            Texto(sb, x + lb / 2, topo - 5, $"{sinal}{N(Math.Abs(passos[i].Valor))}", 9, passos[i].Total ? "#0F2A44" : passos[i].Cor, negrito: true);
            var linhas = DividirRotulo(passos[i].Rotulo, (int)Math.Max(10, slot / 4.2));
            for (var l = 0; l < linhas.Count && l < 2; l++)
                Texto(sb, margemEsq + slot * i + slot / 2, yBase + 12 + l * 9, linhas[l], 7.2, CorTexto, negrito: passos[i].Total);
            if (i < passos.Count - 1)
            {
                var yLig = Y(ate);
                LinhaTracejada(sb, x + lb, margemEsq + slot * (i + 1) + (slot - lb) / 2, yLig, "#94A3B8", 0.8, 3, 2);
            }
        }
        sb.Append("</svg>");
        return sb.ToString();
    }

    /// <summary>Linha simples com valores decimais (ex.: tempo médio por mês), com marcadores e
    /// valor escrito em cada ponto. Valores nulos interrompem a linha.</summary>
    public static string LinhaValores(double largura, double altura, IReadOnlyList<string> rotulos, IReadOnlyList<double?> valores,
        string cor, string sufixo, int casas = 1)
    {
        var sb = Inicio(largura, altura);
        const double margemEsq = 30, margemDir = 10, margemTopo = 18, margemBase = 22;
        var yBase = altura - margemBase;
        var (max, passo) = Escala(Math.Max(1, valores.Where(v => v != null).Select(v => v!.Value).DefaultIfEmpty(0).Max()));
        GrelhaY(sb, margemEsq, largura - margemDir, margemTopo, yBase, max, passo);
        var slot = (largura - margemEsq - margemDir) / Math.Max(1, rotulos.Count);
        double Px(int i) => margemEsq + slot * i + slot / 2;
        double Py(double v) => yBase - (yBase - margemTopo) * v / max;
        for (var i = 0; i < rotulos.Count; i++) Texto(sb, Px(i), yBase + 13, rotulos[i], 7.2, CorTextoSuave);
        var segmento = new List<string>();
        void Fechar()
        {
            if (segmento.Count >= 2)
                sb.Append($"<polyline points=\"{string.Join(" ", segmento)}\" fill=\"none\" stroke=\"{cor}\" stroke-width=\"2\" stroke-linejoin=\"round\" />");
            segmento.Clear();
        }
        for (var i = 0; i < valores.Count; i++)
        {
            if (valores[i] is { } v) segmento.Add($"{F(Px(i))},{F(Py(v))}"); else Fechar();
        }
        Fechar();
        for (var i = 0; i < valores.Count; i++)
        {
            if (valores[i] is not { } v) continue;
            sb.Append($"<circle cx=\"{F(Px(i))}\" cy=\"{F(Py(v))}\" r=\"3\" fill=\"#FFFFFF\" stroke=\"{cor}\" stroke-width=\"1.6\" />");
            Texto(sb, Px(i), Py(v) - 6, $"{N(v, casas)}{sufixo}", 7, "#0F2A44", negrito: true);
        }
        sb.Append("</svg>");
        return sb.ToString();
    }
    /// <summary>
    /// Mapa para o Guia de Visitas: freguesias em tons claros e as escolas a visitar como marcadores
    /// numerados (o mesmo número da lista), mais a sede do Município como ponto de partida.
    /// </summary>
    public static string MapaVisitas(double largura, double altura, IReadOnlyList<FreguesiaMapa> freguesias,
        IReadOnlyList<(double Lon, double Lat, string Rotulo)> marcadores, (double Lon, double Lat)? sede, string cor, string corSede)
    {
        var sb = Inicio(largura, altura);
        var todos = freguesias.SelectMany(f => Pares(f.LonLat)).ToList();
        if (todos.Count == 0) { sb.Append("</svg>"); return sb.ToString(); }
        var lonMin = todos.Min(p => p.Lon); var lonMax = todos.Max(p => p.Lon);
        var latMin = todos.Min(p => p.Lat); var latMax = todos.Max(p => p.Lat);
        var k = Math.Cos((latMin + latMax) / 2 * Math.PI / 180);
        const double margem = 8;
        var escala = Math.Min((largura - 2 * margem) / ((lonMax - lonMin) * k), (altura - 2 * margem) / (latMax - latMin));
        var ox = (largura - (lonMax - lonMin) * k * escala) / 2; var oy = (altura - (latMax - latMin) * escala) / 2;
        double X(double lon) => ox + (lon - lonMin) * k * escala;
        double Y(double lat) => oy + (latMax - lat) * escala;

        foreach (var f in freguesias)
        {
            var pts = string.Join(" ", Pares(f.LonLat).Select(p => $"{F(X(p.Lon))},{F(Y(p.Lat))}"));
            sb.Append($"<polygon points=\"{pts}\" fill=\"#EEF2F7\" stroke=\"#FFFFFF\" stroke-width=\"1.3\" stroke-linejoin=\"round\" />");
        }
        foreach (var f in freguesias)
        {
            var (cx, cy) = Centroide(Pares(f.LonLat).Select(p => (X(p.Lon), Y(p.Lat))).ToList());
            var linhas = DividirRotulo(f.Rotulo, 15);
            for (var i = 0; i < linhas.Count; i++)
                Texto(sb, cx, cy - (linhas.Count - 1) * 3.3 + i * 6.6, linhas[i], 5.2, "#94A3B8", negrito: true);
        }
        if (sede is { } s0)
        {
            var sx = X(s0.Lon); var sy = Y(s0.Lat);
            sb.Append($"<rect x=\"{F(sx - 5)}\" y=\"{F(sy - 5)}\" width=\"10\" height=\"10\" rx=\"2\" fill=\"{corSede}\" stroke=\"#FFFFFF\" stroke-width=\"1.2\" transform=\"rotate(45 {F(sx)} {F(sy)})\" />");
            Texto(sb, sx + 9, sy + 3, "Sede", 7, corSede, "start", negrito: true);
        }
        foreach (var m in marcadores.Reverse())
        {
            var mx = X(m.Lon); var my = Y(m.Lat);
            // alfinete: círculo com ponta
            sb.Append($"<polygon points=\"{F(mx - 4)},{F(my - 9)} {F(mx + 4)},{F(my - 9)} {F(mx)},{F(my)}\" fill=\"{cor}\" />");
            sb.Append($"<circle cx=\"{F(mx)}\" cy=\"{F(my - 12)}\" r=\"7.5\" fill=\"{cor}\" stroke=\"#FFFFFF\" stroke-width=\"1.2\" />");
            Texto(sb, mx, my - 9.4, m.Rotulo, m.Rotulo.Length > 1 ? 6.8 : 7.6, "#FFFFFF", negrito: true);
        }
        sb.Append("</svg>");
        return sb.ToString();
    }
}
