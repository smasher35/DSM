using System.Globalization;
using System.Security;
using System.Text;

namespace LeiriaDISIA.Services.RelatorioAnual;

/// <summary>
/// Gráficos do Relatório Anual, desenhados em SVG (vetorial: nítidos a qualquer zoom e na
/// impressão). Cada método recebe a largura/altura disponíveis (em pontos, as que o QuestPDF dá
/// ao elemento .Svg(size => ...)) e devolve o SVG completo.
///
/// REGRA: todos os números escritos no SVG (coordenadas, tamanhos) passam por <see cref="F"/>,
/// que usa CultureInfo.InvariantCulture — num Windows em português o separador decimal é a
/// vírgula, o que partia as coordenadas (ver RelatorioMensalPdfService.Capa.cs). Os números que
/// aparecem como TEXTO para o leitor usam a cultura pt-PT (<see cref="N"/>).
/// </summary>
internal static partial class GraficosSvg
{
    /// <summary>Tipo de letra dos textos dentro dos gráficos. O motor de SVG do QuestPDF NÃO aceita
    /// listas ("Segoe UI, Arial, sans-serif") — com uma lista cai sempre numa letra serifada —, por
    /// isso indica-se um único nome, o mesmo do resto do relatório (existe em todos os Windows).</summary>
    public static string Fonte { get; set; } = "Segoe UI";
    public const string CorTexto = "#334155";
    public const string CorTextoSuave = "#64748B";
    public const string CorGrelha = "#E2E8F0";
    public const string CorEixo = "#CBD5E1";

    private static readonly CultureInfo Pt = new("pt-PT");

    public static string F(double v) => Math.Round(v, 2).ToString(CultureInfo.InvariantCulture);
    public static string N(double v, int casas = 0) => v.ToString(casas == 0 ? "#,##0" : "#,##0." + new string('0', casas), Pt);
    private static string X(string texto) => SecurityElement.Escape(texto) ?? "";

    private static StringBuilder Inicio(double largura, double altura)
    {
        var sb = new StringBuilder();
        sb.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{F(largura)}\" height=\"{F(altura)}\" viewBox=\"0 0 {F(largura)} {F(altura)}\">");
        return sb;
    }

    private static void Texto(StringBuilder sb, double x, double y, string texto, double tamanho, string cor,
        string ancora = "middle", bool negrito = false, double rotacao = 0)
    {
        var transform = rotacao != 0 ? $" transform=\"rotate({F(rotacao)} {F(x)} {F(y)})\"" : "";
        sb.Append($"<text x=\"{F(x)}\" y=\"{F(y)}\" font-family=\"{Fonte}\" font-size=\"{F(tamanho)}\" fill=\"{cor}\" " +
                  $"text-anchor=\"{ancora}\"{(negrito ? " font-weight=\"bold\"" : "")}{transform}>{X(texto)}</text>");
    }

    /// <summary>Escala "bonita" para o eixo Y: máximo arredondado e nº de divisões.</summary>
    private static (double Max, double Passo) Escala(double maximo, int divisoesAlvo = 4)
    {
        if (maximo <= 0) return (divisoesAlvo, 1);
        var bruto = maximo / divisoesAlvo;
        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(bruto)));
        var normalizado = bruto / magnitude;
        var passo = (normalizado <= 1 ? 1 : normalizado <= 2 ? 2 : normalizado <= 2.5 ? 2.5 : normalizado <= 5 ? 5 : 10) * magnitude;
        if (passo < 1) passo = 1;
        return (Math.Ceiling(maximo / passo) * passo, passo);
    }

    /// <summary>Linha horizontal tracejada desenhada como pequenos segmentos: o atributo
    /// stroke-dasharray não é desenhado corretamente no PDF (os intervalos saíam escuros).</summary>
    private static void LinhaTracejada(StringBuilder sb, double x0, double x1, double y, string cor, double espessura,
        double traco = 5, double intervalo = 3)
    {
        for (var x = x0; x < x1; x += traco + intervalo)
            sb.Append($"<line x1=\"{F(x)}\" y1=\"{F(y)}\" x2=\"{F(Math.Min(x + traco, x1))}\" y2=\"{F(y)}\" stroke=\"{cor}\" stroke-width=\"{F(espessura)}\" />");
    }

    private static void GrelhaY(StringBuilder sb, double x0, double x1, double yTopo, double yBase, double max, double passo)
    {
        for (var v = 0.0; v <= max + 0.001; v += passo)
        {
            var y = yBase - (yBase - yTopo) * v / max;
            sb.Append($"<line x1=\"{F(x0)}\" y1=\"{F(y)}\" x2=\"{F(x1)}\" y2=\"{F(y)}\" stroke=\"{(v == 0 ? CorEixo : CorGrelha)}\" stroke-width=\"{(v == 0 ? "1" : "0.6")}\" />");
            Texto(sb, x0 - 5, y + 3, N(v), 7, CorTextoSuave, "end");
        }
    }

    /// <summary>
    /// Colunas (ex.: intervenções por mês), com valor por cima de cada coluna, destaque da maior,
    /// linha tracejada da média (opcional) e, se indicado, uma segunda série em linha (ex.: ano
    /// anterior). <paramref name="limiteMedia"/> = nº de categorias que entram na média (para o
    /// ano em curso não contar meses futuros).
    /// </summary>
    public static string Colunas(double largura, double altura, IReadOnlyList<string> rotulos, IReadOnlyList<int> valores,
        string cor, string corDestaque, bool mostrarMedia = true, int? limiteMedia = null, string rotuloMedia = "Média",
        IReadOnlyList<int>? serieComparacao = null, string? rotuloComparacao = null, int? indiceDestaque = null,
        bool rotuloMediaAEsquerda = false)
    {
        var sb = Inicio(largura, altura);
        const double margemEsq = 30, margemDir = 8, margemTopo = 16, margemBase = 22;
        var yBase = altura - margemBase;
        var largUtil = largura - margemEsq - margemDir;
        var n = Math.Max(1, valores.Count);
        var maxValor = Math.Max(valores.DefaultIfEmpty(0).Max(), serieComparacao?.DefaultIfEmpty(0).Max() ?? 0);
        var (max, passo) = Escala(maxValor);
        GrelhaY(sb, margemEsq, largura - margemDir, margemTopo, yBase, max, passo);

        var slot = largUtil / n;
        var larguraColuna = Math.Min(34, slot * 0.62);
        var indiceMaior = indiceDestaque ?? (valores.Count == 0 ? -1 : valores.ToList().IndexOf(valores.Max()));

        for (var i = 0; i < valores.Count; i++)
        {
            var v = valores[i];
            var h = (yBase - margemTopo) * v / max;
            var x = margemEsq + slot * i + (slot - larguraColuna) / 2;
            var c = i == indiceMaior && v > 0 ? corDestaque : cor;
            if (v > 0)
            {
                sb.Append($"<rect x=\"{F(x)}\" y=\"{F(yBase - h)}\" width=\"{F(larguraColuna)}\" height=\"{F(h)}\" rx=\"2.5\" fill=\"{c}\" />");
                Texto(sb, x + larguraColuna / 2, yBase - h - 4, N(v), 7.5, i == indiceMaior ? corDestaque : CorTexto, negrito: true);
            }
            Texto(sb, margemEsq + slot * i + slot / 2, yBase + 13, rotulos[i], 7.5, CorTextoSuave);
        }

        if (serieComparacao != null && serieComparacao.Count == valores.Count)
        {
            var pts = string.Join(" ", serieComparacao.Select((v, i) =>
                $"{F(margemEsq + slot * i + slot / 2)},{F(yBase - (yBase - margemTopo) * v / max)}"));
            sb.Append($"<polyline points=\"{pts}\" fill=\"none\" stroke=\"#94A3B8\" stroke-width=\"1.5\" />");
            if (rotuloComparacao != null) Texto(sb, largura - margemDir, 9, rotuloComparacao, 7, "#94A3B8", "end");
        }

        if (mostrarMedia && valores.Count > 0)
        {
            var nMedia = Math.Clamp(limiteMedia ?? valores.Count, 1, valores.Count);
            var media = valores.Take(nMedia).Average();
            if (media > 0)
            {
                var y = yBase - (yBase - margemTopo) * media / max;
                LinhaTracejada(sb, margemEsq, largura - margemDir, y, "#F59E0B", 1.2);
                if (rotuloMediaAEsquerda)
                    Texto(sb, margemEsq + 4, margemTopo - 6, $"— {rotuloMedia}: {N(media, 1)}", 7, "#B45309", "start", negrito: true);
                else
                    Texto(sb, largura - margemDir - 2, y - 4, $"{rotuloMedia}: {N(media, 1)}", 7, "#B45309", "end", negrito: true);
            }
        }

        sb.Append("</svg>");
        return sb.ToString();
    }

    /// <summary>Colunas agrupadas (2 séries lado a lado, ex.: pedidos recebidos vs concluídos), com legenda.</summary>
    public static string ColunasDuplas(double largura, double altura, IReadOnlyList<string> rotulos,
        IReadOnlyList<int> serieA, string nomeA, string corA, IReadOnlyList<int> serieB, string nomeB, string corB)
    {
        var sb = Inicio(largura, altura);
        const double margemEsq = 30, margemDir = 8, margemTopo = 22, margemBase = 22;
        var yBase = altura - margemBase;
        var largUtil = largura - margemEsq - margemDir;
        var n = Math.Max(1, rotulos.Count);
        var (max, passo) = Escala(Math.Max(serieA.DefaultIfEmpty(0).Max(), serieB.DefaultIfEmpty(0).Max()));
        GrelhaY(sb, margemEsq, largura - margemDir, margemTopo, yBase, max, passo);

        var slot = largUtil / n;
        var lc = Math.Min(14, slot * 0.32);
        for (var i = 0; i < rotulos.Count; i++)
        {
            var centro = margemEsq + slot * i + slot / 2;
            void Barra(int v, double x, string cor)
            {
                if (v <= 0) return;
                var h = (yBase - margemTopo) * v / max;
                sb.Append($"<rect x=\"{F(x)}\" y=\"{F(yBase - h)}\" width=\"{F(lc)}\" height=\"{F(h)}\" rx=\"2\" fill=\"{cor}\" />");
                Texto(sb, x + lc / 2, yBase - h - 3, N(v), 6.5, CorTexto, negrito: true);
            }
            Barra(serieA[i], centro - lc - 1, corA);
            Barra(serieB[i], centro + 1, corB);
            Texto(sb, centro, yBase + 13, rotulos[i], 7.5, CorTextoSuave);
        }

        // Legenda
        var lx = largura - margemDir;
        Texto(sb, lx, 10, nomeB, 7.5, CorTexto, "end");
        var larguraB = nomeB.Length * 3.9 + 14;
        sb.Append($"<rect x=\"{F(lx - larguraB)}\" y=\"3\" width=\"9\" height=\"9\" rx=\"2\" fill=\"{corB}\" />");
        var xA = lx - larguraB - 12;
        Texto(sb, xA, 10, nomeA, 7.5, CorTexto, "end");
        sb.Append($"<rect x=\"{F(xA - nomeA.Length * 3.9 - 14)}\" y=\"3\" width=\"9\" height=\"9\" rx=\"2\" fill=\"{corA}\" />");

        sb.Append("</svg>");
        return sb.ToString();
    }

    /// <summary>
    /// Barras horizontais com rótulo à esquerda, barra proporcional e valor (e percentagem do
    /// total, opcional) à direita. <paramref name="cores"/>: uma cor por item, ou null para usar
    /// <paramref name="corUnica"/>.
    /// </summary>
    public static string BarrasHorizontais(double largura, IReadOnlyList<(string Rotulo, int Valor)> itens,
        string corUnica, IReadOnlyList<string>? cores = null, bool mostrarPercentagem = true,
        double larguraRotulo = 150, double alturaLinha = 20, int? total = null, Func<int, string>? formatarValor = null)
    {
        var altura = Math.Max(alturaLinha, itens.Count * alturaLinha) + 4;
        var sb = Inicio(largura, altura);
        var max = Math.Max(1, itens.Count == 0 ? 0 : itens.Max(i => i.Valor));
        var soma = total ?? itens.Sum(i => i.Valor);
        const double larguraValor = 62;
        var largBarra = largura - larguraRotulo - larguraValor - 8;

        for (var i = 0; i < itens.Count; i++)
        {
            var (rotulo, valor) = itens[i];
            var y = i * alturaLinha + 2;
            var cor = cores != null && i < cores.Count ? cores[i] : corUnica;
            Texto(sb, larguraRotulo - 6, y + alturaLinha / 2 + 3, Encurtar(rotulo, (int)(larguraRotulo / 4.3)), 7.8, CorTexto, "end");
            sb.Append($"<rect x=\"{F(larguraRotulo)}\" y=\"{F(y + alturaLinha * 0.2)}\" width=\"{F(largBarra)}\" height=\"{F(alturaLinha * 0.6)}\" rx=\"3\" fill=\"#F1F5F9\" />");
            var w = Math.Max(valor > 0 ? 3 : 0, largBarra * valor / max);
            if (w > 0)
                sb.Append($"<rect x=\"{F(larguraRotulo)}\" y=\"{F(y + alturaLinha * 0.2)}\" width=\"{F(w)}\" height=\"{F(alturaLinha * 0.6)}\" rx=\"3\" fill=\"{cor}\" />");
            var textoValor = formatarValor != null ? formatarValor(valor)
                : mostrarPercentagem && soma > 0 ? $"{N(valor)}  ({N(100.0 * valor / soma, 1)}%)" : N(valor);
            Texto(sb, larguraRotulo + largBarra + 6, y + alturaLinha / 2 + 3, textoValor, 7.8, CorTexto, "start", negrito: true);
        }

        sb.Append("</svg>");
        return sb.ToString();
    }

    /// <summary>Altura que <see cref="BarrasHorizontais"/> vai ocupar, para reservar o espaço certo.</summary>
    public static float AlturaBarrasHorizontais(int nItens, double alturaLinha = 20) =>
        (float)(Math.Max(alturaLinha, nItens * alturaLinha) + 4);

    /// <summary>Gráfico circular em anel (donut), com texto ao centro e legenda à direita (valor e %).</summary>
    public static string Donut(double largura, double altura, IReadOnlyList<(string Rotulo, int Valor, string Cor)> fatias,
        string textoCentro, string subtextoCentro, bool legenda = true)
    {
        var sb = Inicio(largura, altura);
        var raio = Math.Min(altura / 2 - 4, legenda ? largura * 0.2 : largura / 2 - 4);
        var cx = legenda ? raio + 6 : largura / 2;
        var cy = altura / 2;
        var espessura = raio * 0.34;
        var r = raio - espessura / 2;
        var total = fatias.Sum(f => f.Valor);
        var circ = 2 * Math.PI * r;

        sb.Append($"<circle cx=\"{F(cx)}\" cy=\"{F(cy)}\" r=\"{F(r)}\" fill=\"none\" stroke=\"#F1F5F9\" stroke-width=\"{F(espessura)}\" />");
        if (total > 0)
        {
            var inicio = -90.0;
            foreach (var f in fatias.Where(f => f.Valor > 0))
            {
                var angulo = 360.0 * f.Valor / total;
                if (angulo >= 359.99)
                {
                    sb.Append($"<circle cx=\"{F(cx)}\" cy=\"{F(cy)}\" r=\"{F(r)}\" fill=\"none\" stroke=\"{f.Cor}\" stroke-width=\"{F(espessura)}\" />");
                    break;
                }
                var fim = inicio + angulo;
                var a0 = inicio * Math.PI / 180; var a1 = fim * Math.PI / 180;
                var grande = angulo > 180 ? 1 : 0;
                sb.Append($"<path d=\"M {F(cx + r * Math.Cos(a0))} {F(cy + r * Math.Sin(a0))} A {F(r)} {F(r)} 0 {grande} 1 {F(cx + r * Math.Cos(a1))} {F(cy + r * Math.Sin(a1))}\" " +
                          $"fill=\"none\" stroke=\"{f.Cor}\" stroke-width=\"{F(espessura)}\" />");
                // separador branco fino entre fatias
                sb.Append($"<line x1=\"{F(cx + (r - espessura / 2) * Math.Cos(a1))}\" y1=\"{F(cy + (r - espessura / 2) * Math.Sin(a1))}\" " +
                          $"x2=\"{F(cx + (r + espessura / 2) * Math.Cos(a1))}\" y2=\"{F(cy + (r + espessura / 2) * Math.Sin(a1))}\" stroke=\"#FFFFFF\" stroke-width=\"1.5\" />");
                inicio = fim;
            }
        }
        Texto(sb, cx, cy + 2, textoCentro, raio * 0.36, "#0F2A44", negrito: true);
        Texto(sb, cx, cy + raio * 0.3, subtextoCentro, Math.Max(6.5, raio * 0.13), CorTextoSuave);

        if (legenda)
        {
            // Legenda à direita do anel. Com espaço suficiente: nome à esquerda e "valor · %" à
            // direita, na mesma linha; em painéis estreitos o valor passa para uma 2.ª linha, por
            // baixo do nome, para nada se sobrepor.
            var lx = cx + raio + 18;
            var disponivel = largura - lx - 4;
            var duasLinhas = disponivel < 175;
            var linhas = fatias.Count;
            var alturaLinha = Math.Min(duasLinhas ? 25 : 17, (altura - 6) / Math.Max(1, linhas));
            var y0 = cy - alturaLinha * linhas / 2 + alturaLinha / 2 - (duasLinhas ? 4 : 0);
            for (var i = 0; i < linhas; i++)
            {
                var f = fatias[i];
                var y = y0 + i * alturaLinha;
                var pct = total > 0 ? 100.0 * f.Valor / total : 0;
                var textoValor = $"{N(f.Valor)}  ·  {N(pct, pct > 0 && pct < 1 ? 1 : 0)}%";
                sb.Append($"<rect x=\"{F(lx)}\" y=\"{F(y - 5.5)}\" width=\"9\" height=\"9\" rx=\"2.5\" fill=\"{f.Cor}\" />");
                if (duasLinhas)
                {
                    Texto(sb, lx + 14, y + 2.5, Encurtar(f.Rotulo, (int)((disponivel - 14) / 3.9)), 7.6, CorTexto, "start");
                    Texto(sb, lx + 14, y + 12, textoValor, 7.2, CorTextoSuave, "start", negrito: true);
                }
                else
                {
                    Texto(sb, lx + 14, y + 3, Encurtar(f.Rotulo, (int)((disponivel - 14 - 70) / 4.1)), 8, CorTexto, "start");
                    Texto(sb, largura - 4, y + 3, textoValor, 8, CorTexto, "end", negrito: true);
                }
            }
        }

        sb.Append("</svg>");
        return sb.ToString();
    }

    /// <summary>
    /// Mapa de calor (ex.: agrupamento × mês): cada célula com cor proporcional ao valor e o valor
    /// escrito. Linhas com rótulo à esquerda; colunas com rótulo em cima; total por linha à direita.
    /// </summary>
    public static string MapaCalor(double largura, IReadOnlyList<string> linhas, IReadOnlyList<string> colunas,
        IReadOnlyList<IReadOnlyList<int>> valores, string corBase = "#1F4E79", double larguraRotulo = 64,
        double alturaCelula = 19, bool totalLinha = true, IReadOnlyList<bool>? colunasAtivas = null)
    {
        var altura = 18 + linhas.Count * alturaCelula + 2;
        var sb = Inicio(largura, altura);
        var larguraTotal = totalLinha ? 34 : 0;
        var larguraCelula = (largura - larguraRotulo - larguraTotal) / Math.Max(1, colunas.Count);
        var max = Math.Max(1, valores.SelectMany(v => v).DefaultIfEmpty(0).Max());

        for (var c = 0; c < colunas.Count; c++)
            Texto(sb, larguraRotulo + larguraCelula * c + larguraCelula / 2, 11, colunas[c], 7, CorTextoSuave, negrito: true);
        if (totalLinha) Texto(sb, largura - larguraTotal / 2, 11, "Total", 7, CorTextoSuave, negrito: true);

        for (var l = 0; l < linhas.Count; l++)
        {
            var y = 18 + l * alturaCelula;
            Texto(sb, larguraRotulo - 6, y + alturaCelula / 2 + 3, linhas[l], 7.5, CorTexto, "end", negrito: true);
            for (var c = 0; c < colunas.Count; c++)
            {
                var v = valores[l][c];
                var x = larguraRotulo + larguraCelula * c;
                var ativa = colunasAtivas == null || colunasAtivas[c];
                var intensidade = v == 0 ? 0 : 0.12 + 0.88 * v / max;
                var fundo = !ativa ? "#FAFAFA" : v == 0 ? "#F8FAFC" : corBase;
                var opacidade = v == 0 || !ativa ? 1 : intensidade;
                sb.Append($"<rect x=\"{F(x + 1)}\" y=\"{F(y + 1)}\" width=\"{F(larguraCelula - 2)}\" height=\"{F(alturaCelula - 2)}\" rx=\"2.5\" fill=\"{fundo}\" fill-opacity=\"{F(opacidade)}\" />");
                if (v > 0)
                    Texto(sb, x + larguraCelula / 2, y + alturaCelula / 2 + 3, N(v), 7.2, intensidade > 0.55 ? "#FFFFFF" : CorTexto, negrito: intensidade > 0.55);
                else if (ativa)
                    Texto(sb, x + larguraCelula / 2, y + alturaCelula / 2 + 3, "·", 7.2, "#CBD5E1");
            }
            if (totalLinha)
                Texto(sb, largura - larguraTotal / 2, y + alturaCelula / 2 + 3, N(valores[l].Sum()), 7.8, "#0F2A44", negrito: true);
        }

        sb.Append("</svg>");
        return sb.ToString();
    }

    public static float AlturaMapaCalor(int nLinhas, double alturaCelula = 19) => (float)(18 + nLinhas * alturaCelula + 2);

    /// <summary>Colunas empilhadas por mês (ex.: tipologia das intervenções), com total no topo e legenda por baixo.</summary>
    public static string ColunasEmpilhadas(double largura, double altura, IReadOnlyList<string> rotulos,
        IReadOnlyList<(string Nome, string Cor, IReadOnlyList<int> Valores)> series)
    {
        var sb = Inicio(largura, altura);
        const double margemEsq = 30, margemDir = 8, margemTopo = 16;
        const double alturaLegenda = 18;
        var margemBase = 22 + alturaLegenda;
        var yBase = altura - margemBase;
        var largUtil = largura - margemEsq - margemDir;
        var n = Math.Max(1, rotulos.Count);
        var totais = Enumerable.Range(0, rotulos.Count).Select(i => series.Sum(s => s.Valores[i])).ToList();
        var (max, passo) = Escala(totais.DefaultIfEmpty(0).Max());
        GrelhaY(sb, margemEsq, largura - margemDir, margemTopo, yBase, max, passo);

        var slot = largUtil / n;
        var lc = Math.Min(30, slot * 0.6);
        for (var i = 0; i < rotulos.Count; i++)
        {
            var x = margemEsq + slot * i + (slot - lc) / 2;
            var y = yBase;
            foreach (var s in series)
            {
                var v = s.Valores[i];
                if (v <= 0) continue;
                var h = (yBase - margemTopo) * v / max;
                y -= h;
                sb.Append($"<rect x=\"{F(x)}\" y=\"{F(y)}\" width=\"{F(lc)}\" height=\"{F(h)}\" fill=\"{s.Cor}\" stroke=\"#FFFFFF\" stroke-width=\"0.6\" />");
            }
            if (totais[i] > 0) Texto(sb, x + lc / 2, y - 4, N(totais[i]), 7.2, CorTexto, negrito: true);
            Texto(sb, margemEsq + slot * i + slot / 2, yBase + 13, rotulos[i], 7.5, CorTextoSuave);
        }

        // Legenda centrada por baixo
        var larguras = series.Select(s => s.Nome.Length * 4.1 + 26).ToList();
        var lx = Math.Max(margemEsq, (largura - larguras.Sum()) / 2);
        var ly = altura - 7;
        for (var s = 0; s < series.Count; s++)
        {
            sb.Append($"<rect x=\"{F(lx)}\" y=\"{F(ly - 8)}\" width=\"9\" height=\"9\" rx=\"2\" fill=\"{series[s].Cor}\" />");
            Texto(sb, lx + 13, ly, series[s].Nome, 7.5, CorTexto, "start");
            lx += larguras[s];
        }

        sb.Append("</svg>");
        return sb.ToString();
    }

    /// <summary>Barra única dividida em segmentos (ex.: níveis de obsolescência), com legenda por baixo.</summary>
    public static string BarraSegmentada(double largura, IReadOnlyList<(string Rotulo, int Valor, string Cor)> segmentos)
    {
        const double altura = 48;
        var sb = Inicio(largura, altura);
        var total = Math.Max(1, segmentos.Sum(s => s.Valor));
        var x = 0.0;
        const double h = 18;
        sb.Append($"<rect x=\"0\" y=\"0\" width=\"{F(largura)}\" height=\"{F(h)}\" rx=\"5\" fill=\"#F1F5F9\" />");
        foreach (var s in segmentos.Where(s => s.Valor > 0))
        {
            var w = largura * s.Valor / total;
            sb.Append($"<rect x=\"{F(x)}\" y=\"0\" width=\"{F(w)}\" height=\"{F(h)}\" fill=\"{s.Cor}\" stroke=\"#FFFFFF\" stroke-width=\"1\" />");
            if (w > 34) Texto(sb, x + w / 2, h / 2 + 3.2, $"{N(100.0 * s.Valor / total, 0)}%", 7.5, "#FFFFFF", negrito: true);
            x += w;
        }
        var larguraItem = largura / Math.Max(1, segmentos.Count);
        for (var i = 0; i < segmentos.Count; i++)
        {
            var s = segmentos[i];
            var lx = i * larguraItem;
            sb.Append($"<rect x=\"{F(lx)}\" y=\"{F(h + 12)}\" width=\"9\" height=\"9\" rx=\"2\" fill=\"{s.Cor}\" />");
            Texto(sb, lx + 13, h + 20, $"{s.Rotulo}: {N(s.Valor)}", 7.5, CorTexto, "start");
        }
        sb.Append("</svg>");
        return sb.ToString();
    }

    /// <summary>Anel de progresso (ex.: cobertura de escolas), com a percentagem ao centro.</summary>
    public static string AnelProgresso(double tamanho, double percentagem, string cor, string subtexto)
    {
        var sb = Inicio(tamanho, tamanho);
        var c = tamanho / 2;
        var espessura = tamanho * 0.11;
        var r = c - espessura / 2 - 1;
        sb.Append($"<circle cx=\"{F(c)}\" cy=\"{F(c)}\" r=\"{F(r)}\" fill=\"none\" stroke=\"#E2E8F0\" stroke-width=\"{F(espessura)}\" />");
        var p = Math.Clamp(percentagem, 0, 100);
        if (p >= 99.99)
            sb.Append($"<circle cx=\"{F(c)}\" cy=\"{F(c)}\" r=\"{F(r)}\" fill=\"none\" stroke=\"{cor}\" stroke-width=\"{F(espessura)}\" />");
        else if (p > 0)
        {
            var a1 = (-90 + 360 * p / 100) * Math.PI / 180;
            sb.Append($"<path d=\"M {F(c)} {F(c - r)} A {F(r)} {F(r)} 0 {(p > 50 ? 1 : 0)} 1 {F(c + r * Math.Cos(a1))} {F(c + r * Math.Sin(a1))}\" " +
                      $"fill=\"none\" stroke=\"{cor}\" stroke-width=\"{F(espessura)}\" stroke-linecap=\"round\" />");
        }
        Texto(sb, c, c + tamanho * 0.06, $"{N(p, 0)}%", tamanho * 0.2, "#0F2A44", negrito: true);
        Texto(sb, c, c + tamanho * 0.2, subtexto, Math.Max(6, tamanho * 0.075), CorTextoSuave);
        sb.Append("</svg>");
        return sb.ToString();
    }

    /// <summary>Fundo arredondado (cartões): retângulo com cantos arredondados, cor de fundo, contorno
    /// e, opcionalmente, uma faixa de cor à esquerda.</summary>
    public static string Cartao(double largura, double altura, string fundo, string contorno, string? corFaixa = null,
        double raio = 7)
    {
        var sb = Inicio(largura, altura);
        sb.Append($"<rect x=\"0.5\" y=\"0.5\" width=\"{F(largura - 1)}\" height=\"{F(altura - 1)}\" rx=\"{F(raio)}\" fill=\"{fundo}\" stroke=\"{contorno}\" stroke-width=\"0.8\" />");
        if (corFaixa != null)
        {
            sb.Append($"<clipPath id=\"c\"><rect x=\"0.5\" y=\"0.5\" width=\"{F(largura - 1)}\" height=\"{F(altura - 1)}\" rx=\"{F(raio)}\" /></clipPath>");
            sb.Append($"<rect x=\"0\" y=\"0\" width=\"4\" height=\"{F(altura)}\" fill=\"{corFaixa}\" clip-path=\"url(#c)\" />");
        }
        sb.Append("</svg>");
        return sb.ToString();
    }

    /// <summary>
    /// Barras horizontais a 100% (uma por categoria), divididas pelas séries indicadas — ex.: para
    /// cada faixa de memória, a percentagem de computadores com HDD / SSD / NVMe. Percentagem escrita
    /// dentro de cada segmento (quando cabe), nº de casos à direita e legenda no topo.
    /// </summary>
    public static string Barras100(double largura, IReadOnlyList<(string Rotulo, IReadOnlyList<int> Valores)> linhas,
        IReadOnlyList<(string Nome, string Cor)> series, double larguraRotulo = 130, double alturaLinha = 22, bool legenda = true)
    {
        var topo = legenda ? 20.0 : 2.0;
        var altura = AlturaBarras100(linhas.Count, alturaLinha, legenda);
        var sb = Inicio(largura, altura);
        const double larguraTotal = 40;
        var largBarra = largura - larguraRotulo - larguraTotal - 4;

        if (legenda)
        {
            var lx = larguraRotulo;
            foreach (var (nome, cor) in series)
            {
                sb.Append($"<rect x=\"{F(lx)}\" y=\"3\" width=\"9\" height=\"9\" rx=\"2\" fill=\"{cor}\" />");
                Texto(sb, lx + 13, 11, nome, 7.5, CorTexto, "start");
                lx += nome.Length * 4.2 + 30;
            }
            Texto(sb, largura - 2, 11, "nº", 7, CorTextoSuave, "end", negrito: true);
        }

        for (var i = 0; i < linhas.Count; i++)
        {
            var (rotulo, valores) = linhas[i];
            var y = topo + i * alturaLinha;
            var yb = y + alturaLinha * 0.16;
            var hb = alturaLinha * 0.68;
            var total = valores.Sum();
            Texto(sb, larguraRotulo - 7, y + alturaLinha / 2 + 3, Encurtar(rotulo, (int)(larguraRotulo / 4.2)), 7.8, CorTexto, "end");
            sb.Append($"<clipPath id=\"b{i}\"><rect x=\"{F(larguraRotulo)}\" y=\"{F(yb)}\" width=\"{F(largBarra)}\" height=\"{F(hb)}\" rx=\"3.5\" /></clipPath>");
            sb.Append($"<rect x=\"{F(larguraRotulo)}\" y=\"{F(yb)}\" width=\"{F(largBarra)}\" height=\"{F(hb)}\" rx=\"3.5\" fill=\"#F1F5F9\" />");
            var x = larguraRotulo;
            for (var s2 = 0; s2 < series.Count && total > 0; s2++)
            {
                var v = s2 < valores.Count ? valores[s2] : 0;
                if (v <= 0) continue;
                var w = largBarra * v / total;
                sb.Append($"<rect x=\"{F(x)}\" y=\"{F(yb)}\" width=\"{F(w)}\" height=\"{F(hb)}\" fill=\"{series[s2].Cor}\" clip-path=\"url(#b{i})\" />");
                if (x > larguraRotulo)
                    sb.Append($"<line x1=\"{F(x)}\" y1=\"{F(yb)}\" x2=\"{F(x)}\" y2=\"{F(yb + hb)}\" stroke=\"#FFFFFF\" stroke-width=\"1\" />");
                if (w >= 26)
                    Texto(sb, x + w / 2, yb + hb / 2 + 2.8, $"{N(100.0 * v / total)}%", 7, "#FFFFFF", negrito: true);
                x += w;
            }
            Texto(sb, largura - 2, y + alturaLinha / 2 + 3, N(total), 8, "#0F2A44", "end", negrito: true);
        }

        sb.Append("</svg>");
        return sb.ToString();
    }

    public static float AlturaBarras100(int nLinhas, double alturaLinha = 22, bool legenda = true) =>
        (float)((legenda ? 20 : 2) + nLinhas * alturaLinha + 2);

    /// <summary>
    /// Gráfico de dispersão (ex.: ano de aquisição × memória RAM, cor = tipo de disco). Valores de
    /// Y discretos (4, 8, 16 GB…) são espalhados ligeiramente na vertical e na horizontal, de forma
    /// determinística, para os pontos coincidentes não ficarem escondidos uns atrás dos outros.
    /// </summary>
    public static string Dispersao(double largura, double altura, IReadOnlyList<(double X, double Y, string Cor)> pontos,
        double xMin, double xMax, IReadOnlyList<double> marcasY, string rotuloY, string rotuloX,
        IReadOnlyList<(string Nome, string Cor)> legenda, Func<double, string>? formatarY = null)
    {
        var sb = Inicio(largura, altura);
        const double margemEsq = 40, margemDir = 10, margemTopo = 22, margemBase = 30;
        var x0 = margemEsq; var x1 = largura - margemDir;
        var yTopo = margemTopo; var yBase = altura - margemBase;
        var n = marcasY.Count;
        // Eixo Y por categorias igualmente espaçadas (escala ordinal: 2, 4, 8, 16, 32 GB).
        double YDe(double v)
        {
            var idx = 0; var melhor = double.MaxValue;
            for (var i = 0; i < n; i++) { var dlt = Math.Abs(marcasY[i] - v); if (dlt < melhor) { melhor = dlt; idx = i; } }
            return yBase - (yBase - yTopo) * (idx + 0.5) / n;
        }
        double XDe(double v) => x0 + (x1 - x0) * (v - xMin) / Math.Max(0.001, xMax - xMin);

        for (var i = 0; i < n; i++)
        {
            var y = yBase - (yBase - yTopo) * (i + 0.5) / n;
            var faixa = (yBase - yTopo) / n;
            sb.Append($"<rect x=\"{F(x0)}\" y=\"{F(y - faixa / 2 + 1)}\" width=\"{F(x1 - x0)}\" height=\"{F(faixa - 2)}\" rx=\"3\" fill=\"{(i % 2 == 0 ? "#F8FAFC" : "#F1F5F9")}\" />");
            Texto(sb, x0 - 6, y + 3, formatarY != null ? formatarY(marcasY[i]) : N(marcasY[i]), 7.2, CorTextoSuave, "end", negrito: true);
        }
        for (var ano = (int)Math.Ceiling(xMin); ano <= xMax; ano++)
        {
            var x = XDe(ano);
            sb.Append($"<line x1=\"{F(x)}\" y1=\"{F(yTopo)}\" x2=\"{F(x)}\" y2=\"{F(yBase)}\" stroke=\"#FFFFFF\" stroke-width=\"1\" />");
            sb.Append($"<line x1=\"{F(x)}\" y1=\"{F(yBase)}\" x2=\"{F(x)}\" y2=\"{F(yBase + 3)}\" stroke=\"{CorEixo}\" stroke-width=\"0.8\" />");
            if ((xMax - xMin) <= 14 || ano % 2 == 0)
                Texto(sb, x, yBase + 12, ano.ToString(CultureInfo.InvariantCulture), 7, CorTextoSuave);
        }
        Texto(sb, (x0 + x1) / 2, altura - 4, rotuloX, 7.2, CorTextoSuave);
        Texto(sb, 9, (yTopo + yBase) / 2, rotuloY, 7.2, CorTextoSuave, rotacao: -90);

        var faixaY = (yBase - yTopo) / Math.Max(1, n);
        for (var i = 0; i < pontos.Count; i++)
        {
            var p = pontos[i];
            // dispersão determinística (sequência de "golden ratio") dentro da faixa da categoria
            var jy = ((i * 0.618034) % 1.0 - 0.5) * faixaY * 0.62;
            var jx = ((i * 0.754877) % 1.0 - 0.5) * 0.35;
            var cx = XDe(Math.Clamp(p.X + jx, xMin, xMax));
            var cy = YDe(p.Y) + jy;
            sb.Append($"<circle cx=\"{F(cx)}\" cy=\"{F(cy)}\" r=\"3.4\" fill=\"{p.Cor}\" fill-opacity=\"0.82\" stroke=\"#FFFFFF\" stroke-width=\"0.7\" />");
        }

        var lx = x0;
        foreach (var (nome, cor) in legenda)
        {
            sb.Append($"<circle cx=\"{F(lx + 4)}\" cy=\"8\" r=\"4\" fill=\"{cor}\" />");
            Texto(sb, lx + 12, 11, nome, 7.5, CorTexto, "start");
            lx += nome.Length * 4.2 + 30;
        }

        sb.Append("</svg>");
        return sb.ToString();
    }

    /// <summary>
    /// Ilustração vetorial de um disco: "HDD" (disco mecânico de 3,5" com prato e braço de
    /// leitura), "SSD" (unidade de 2,5" com chips de memória) ou "NVMe" (módulo M.2 comprido).
    /// </summary>
    public static string IlustracaoDisco(string tipo, double largura, double altura, string cor)
    {
        var sb = Inicio(largura, altura);
        var cx = largura / 2; var cy = altura / 2;
        switch (tipo)
        {
            case "HDD":
            {
                var w = Math.Min(largura * 0.62, altura * 0.78); var h = w * 1.25;
                if (h > altura - 4) { h = altura - 4; w = h / 1.25; }
                var x = cx - w / 2; var y = cy - h / 2;
                sb.Append($"<rect x=\"{F(x)}\" y=\"{F(y)}\" width=\"{F(w)}\" height=\"{F(h)}\" rx=\"{F(w * 0.07)}\" fill=\"#CBD5E1\" stroke=\"#94A3B8\" stroke-width=\"1\" />");
                foreach (var (fx, fy) in new[] { (0.08, 0.06), (0.92, 0.06), (0.08, 0.94), (0.92, 0.94) })
                    sb.Append($"<circle cx=\"{F(x + w * fx)}\" cy=\"{F(y + h * fy)}\" r=\"{F(w * 0.025)}\" fill=\"#94A3B8\" />");
                var r = w * 0.4; var pcx = cx; var pcy = y + h * 0.42;
                sb.Append($"<circle cx=\"{F(pcx)}\" cy=\"{F(pcy)}\" r=\"{F(r)}\" fill=\"#E2E8F0\" stroke=\"#94A3B8\" stroke-width=\"0.8\" />");
                sb.Append($"<circle cx=\"{F(pcx)}\" cy=\"{F(pcy)}\" r=\"{F(r * 0.72)}\" fill=\"none\" stroke=\"#CBD5E1\" stroke-width=\"0.6\" />");
                sb.Append($"<circle cx=\"{F(pcx)}\" cy=\"{F(pcy)}\" r=\"{F(r * 0.45)}\" fill=\"none\" stroke=\"#CBD5E1\" stroke-width=\"0.6\" />");
                sb.Append($"<circle cx=\"{F(pcx)}\" cy=\"{F(pcy)}\" r=\"{F(r * 0.16)}\" fill=\"#94A3B8\" />");
                // braço de leitura
                var bx = x + w * 0.82; var by = y + h * 0.84;
                sb.Append($"<line x1=\"{F(bx)}\" y1=\"{F(by)}\" x2=\"{F(pcx + r * 0.35)}\" y2=\"{F(pcy + r * 0.25)}\" stroke=\"{cor}\" stroke-width=\"{F(w * 0.05)}\" stroke-linecap=\"round\" />");
                sb.Append($"<circle cx=\"{F(bx)}\" cy=\"{F(by)}\" r=\"{F(w * 0.07)}\" fill=\"{cor}\" />");
                break;
            }
            case "SSD":
            {
                var w = Math.Min(largura * 0.62, altura * 0.78); var h = w * 1.4;
                if (h > altura - 4) { h = altura - 4; w = h / 1.4; }
                var x = cx - w / 2; var y = cy - h / 2;
                sb.Append($"<rect x=\"{F(x)}\" y=\"{F(y)}\" width=\"{F(w)}\" height=\"{F(h)}\" rx=\"{F(w * 0.08)}\" fill=\"#1E293B\" />");
                sb.Append($"<rect x=\"{F(x + w * 0.12)}\" y=\"{F(y + h * 0.12)}\" width=\"{F(w * 0.76)}\" height=\"{F(h * 0.42)}\" rx=\"{F(w * 0.04)}\" fill=\"{cor}\" />");
                Texto(sb, cx, y + h * 0.37, "SSD", w * 0.2, "#FFFFFF", negrito: true);
                for (var i = 0; i < 4; i++)
                    sb.Append($"<rect x=\"{F(x + w * 0.14 + i * w * 0.19)}\" y=\"{F(y + h * 0.64)}\" width=\"{F(w * 0.14)}\" height=\"{F(h * 0.12)}\" rx=\"1\" fill=\"#475569\" />");
                sb.Append($"<rect x=\"{F(x + w * 0.2)}\" y=\"{F(y + h * 0.88)}\" width=\"{F(w * 0.6)}\" height=\"{F(h * 0.06)}\" rx=\"1\" fill=\"#94A3B8\" />");
                break;
            }
            default: // NVMe (M.2)
            {
                var w = Math.Min(largura * 0.9, altura * 2.6); var h = w * 0.3;
                var x = cx - w / 2; var y = cy - h / 2;
                sb.Append($"<rect x=\"{F(x)}\" y=\"{F(y)}\" width=\"{F(w)}\" height=\"{F(h)}\" rx=\"{F(h * 0.08)}\" fill=\"#065F46\" />");
                // conector com dentes
                for (var i = 0; i < 7; i++)
                    sb.Append($"<rect x=\"{F(x - h * 0.06)}\" y=\"{F(y + h * 0.1 + i * h * 0.115)}\" width=\"{F(h * 0.1)}\" height=\"{F(h * 0.07)}\" fill=\"#FBBF24\" />");
                sb.Append($"<rect x=\"{F(x + w * 0.08)}\" y=\"{F(y + h * 0.2)}\" width=\"{F(w * 0.18)}\" height=\"{F(h * 0.6)}\" rx=\"1.5\" fill=\"#0F172A\" />");
                sb.Append($"<rect x=\"{F(x + w * 0.32)}\" y=\"{F(y + h * 0.15)}\" width=\"{F(w * 0.24)}\" height=\"{F(h * 0.7)}\" rx=\"1.5\" fill=\"#1E293B\" />");
                sb.Append($"<rect x=\"{F(x + w * 0.6)}\" y=\"{F(y + h * 0.15)}\" width=\"{F(w * 0.24)}\" height=\"{F(h * 0.7)}\" rx=\"1.5\" fill=\"#1E293B\" />");
                Texto(sb, x + w * 0.44, cy + h * 0.1, "NVMe", h * 0.28, cor, negrito: true);
                sb.Append($"<circle cx=\"{F(x + w * 0.94)}\" cy=\"{F(cy)}\" r=\"{F(h * 0.13)}\" fill=\"#FFFFFF\" stroke=\"#94A3B8\" stroke-width=\"0.8\" />");
                break;
            }
        }
        sb.Append("</svg>");
        return sb.ToString();
    }

    /// <summary>Barra de progresso simples (fundo cinzento, preenchimento proporcional), para tabelas.</summary>
    public static string BarraSimples(double largura, double altura, double percentagem, string cor)
    {
        var sb = Inicio(largura, altura);
        var w = largura * Math.Clamp(percentagem, 0, 100) / 100;
        sb.Append($"<rect x=\"0\" y=\"0\" width=\"{F(largura)}\" height=\"{F(altura)}\" rx=\"{F(altura / 2)}\" fill=\"#F1F5F9\" />");
        if (w > 0)
            sb.Append($"<rect x=\"0\" y=\"0\" width=\"{F(Math.Max(w, altura))}\" height=\"{F(altura)}\" rx=\"{F(altura / 2)}\" fill=\"{cor}\" />");
        sb.Append("</svg>");
        return sb.ToString();
    }

    private static string Encurtar(string texto, int maxCaracteres) =>
        maxCaracteres < 4 || texto.Length <= maxCaracteres ? texto : texto[..(maxCaracteres - 1)].TrimEnd() + "…";
}
