using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Panel = System.Windows.Controls.Panel;
using Size = System.Windows.Size;

namespace LeiriaDISIA.Services;

/// <summary>
/// v16.23 — Grelha de cartões que se adapta à largura disponível: em ecrãs largos põe os cartões
/// todos lado a lado (até <see cref="MaxColunas"/>); em ecrãs estreitos (portáteis, modo compacto)
/// passa automaticamente para 2 ou 3 linhas, em vez de espremer os cartões até o texto ficar
/// cortado — era o que acontecia com os UniformGrid de "N colunas, 1 linha" usados nos módulos.
/// Os cartões de cada linha ficam com a mesma altura.
/// </summary>
public class GrelhaAdaptavel : Panel
{
    public static readonly DependencyProperty MinLarguraItemProperty = DependencyProperty.Register(
        nameof(MinLarguraItem), typeof(double), typeof(GrelhaAdaptavel),
        new FrameworkPropertyMetadata(200.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty MaxColunasProperty = DependencyProperty.Register(
        nameof(MaxColunas), typeof(int), typeof(GrelhaAdaptavel),
        new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty EspacoProperty = DependencyProperty.Register(
        nameof(Espaco), typeof(double), typeof(GrelhaAdaptavel),
        new FrameworkPropertyMetadata(12.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    /// <summary>Largura mínima de cada cartão antes de passar para a linha seguinte.</summary>
    public double MinLarguraItem { get => (double)GetValue(MinLarguraItemProperty); set => SetValue(MinLarguraItemProperty, value); }

    /// <summary>Máximo de cartões por linha (0 = todos numa linha, se couberem).</summary>
    public int MaxColunas { get => (int)GetValue(MaxColunasProperty); set => SetValue(MaxColunasProperty, value); }

    /// <summary>Espaço entre cartões, na horizontal e na vertical.</summary>
    public double Espaco { get => (double)GetValue(EspacoProperty); set => SetValue(EspacoProperty, value); }

    private List<UIElement> Visiveis() =>
        InternalChildren.Cast<UIElement>().Where(c => c.Visibility != Visibility.Collapsed).ToList();

    private int Colunas(double largura, int n)
    {
        var max = MaxColunas > 0 ? Math.Min(MaxColunas, n) : n;
        if (max <= 1) return 1;
        if (double.IsInfinity(largura) || largura <= 0) return max;
        var cabem = (int)Math.Floor((largura + Espaco) / (MinLarguraItem + Espaco));
        return Math.Clamp(cabem, 1, max);
    }

    private double[] _alturas = Array.Empty<double>();

    protected override Size MeasureOverride(Size disponivel)
    {
        var itens = Visiveis();
        foreach (UIElement c in InternalChildren)
            if (c.Visibility == Visibility.Collapsed) c.Measure(new Size(0, 0));
        if (itens.Count == 0) return new Size(0, 0);

        var cols = Colunas(disponivel.Width, itens.Count);
        var largura = double.IsInfinity(disponivel.Width) ? MinLarguraItem * cols + Espaco * (cols - 1) : disponivel.Width;
        var larguraItem = Math.Max(0, (largura - Espaco * (cols - 1)) / cols);
        var linhas = (int)Math.Ceiling(itens.Count / (double)cols);
        _alturas = new double[linhas];

        for (var i = 0; i < itens.Count; i++)
        {
            itens[i].Measure(new Size(larguraItem, double.PositiveInfinity));
            var l = i / cols;
            _alturas[l] = Math.Max(_alturas[l], itens[i].DesiredSize.Height);
        }

        return new Size(largura, _alturas.Sum() + Espaco * (linhas - 1));
    }

    protected override Size ArrangeOverride(Size final)
    {
        var itens = Visiveis();
        if (itens.Count == 0) return final;

        var cols = Colunas(final.Width, itens.Count);
        var larguraItem = Math.Max(0, (final.Width - Espaco * (cols - 1)) / cols);
        var linhas = (int)Math.Ceiling(itens.Count / (double)cols);
        if (_alturas.Length != linhas) _alturas = new double[linhas];

        var y = 0.0;
        for (var l = 0; l < linhas; l++)
        {
            for (var c = 0; c < cols; c++)
            {
                var i = l * cols + c;
                if (i >= itens.Count) break;
                itens[i].Arrange(new Rect(c * (larguraItem + Espaco), y, larguraItem, _alturas[l]));
            }
            y += _alturas[l] + Espaco;
        }
        return final;
    }
}

/// <summary>
/// v16.23 — Comportamentos comuns aos ecrãs modernos dos módulos.
/// <list type="bullet">
/// <item><c>AlturaMinima</c> (num ScrollViewer): o conteúdo ocupa exatamente a altura visível
/// (as grelhas com altura "*" continuam a esticar até ao fundo, como antes), mas nunca menos do
/// que este valor — em ecrãs baixos aparece uma barra de deslocamento em vez de os cartões e a
/// lista ficarem esmagados ou cortados.</item>
/// <item><c>Situacao</c> (num TextBlock): mostra "Situação a 3 de dezembro de 2026 · atualizado às
/// 23:44" e volta a atualizar sempre que a janela é reativada (por exemplo, depois de fechar uma
/// janela de edição, quando os dados do módulo são recarregados).</item>
/// </list>
/// </summary>
public static class LayoutModerno
{
    private static readonly CultureInfo Pt = new("pt-PT");

    // ---- AlturaMinima ---------------------------------------------------------------------

    public static readonly DependencyProperty AlturaMinimaProperty = DependencyProperty.RegisterAttached(
        "AlturaMinima", typeof(double), typeof(LayoutModerno), new PropertyMetadata(0.0, AoMudarAlturaMinima));

    public static double GetAlturaMinima(DependencyObject o) => (double)o.GetValue(AlturaMinimaProperty);
    public static void SetAlturaMinima(DependencyObject o, double v) => o.SetValue(AlturaMinimaProperty, v);

    private static void AoMudarAlturaMinima(DependencyObject o, DependencyPropertyChangedEventArgs e)
    {
        if (o is not ScrollViewer sv) return;
        // v16.27: altura inicial ANTES do primeiro layout. Sem isto, na primeira medição o
        // ScrollViewer dá ao conteúdo altura infinita e as grelhas (DataGrid) desenham TODAS as
        // linhas de uma vez, sem virtualização — era isso que tornava lenta a abertura dos módulos
        // com muitos registos (ex.: Equipamento Informático). O valor é depois acertado ao
        // tamanho real da janela em AjustarAltura.
        sv.Initialized -= AoInicializar;
        sv.Initialized += AoInicializar;
        sv.SizeChanged -= Ajustar;
        sv.SizeChanged += Ajustar;
        sv.Loaded -= AjustarAoCarregar;
        sv.Loaded += AjustarAoCarregar;
    }

    private static void AoInicializar(object? sender, EventArgs e)
    {
        if (sender is not ScrollViewer sv || sv.Content is not FrameworkElement conteudo || !double.IsNaN(conteudo.Height)) return;
        var estimada = SystemParameters.WorkArea.Height - 32 - conteudo.Margin.Top - conteudo.Margin.Bottom;
        conteudo.Height = Math.Max(GetAlturaMinima(sv), estimada);
    }

    private static void AjustarAoCarregar(object sender, RoutedEventArgs e) => AjustarAltura((ScrollViewer)sender);
    private static void Ajustar(object sender, SizeChangedEventArgs e) => AjustarAltura((ScrollViewer)sender);

    private static void AjustarAltura(ScrollViewer sv)
    {
        if (sv.Content is not FrameworkElement conteudo) return;
        var visivel = sv.ViewportHeight > 0 ? sv.ViewportHeight : sv.ActualHeight;
        if (visivel <= 0) return;
        var alvo = Math.Max(GetAlturaMinima(sv), visivel - conteudo.Margin.Top - conteudo.Margin.Bottom);
        if (Math.Abs(conteudo.Height - alvo) > 0.5 || double.IsNaN(conteudo.Height)) conteudo.Height = alvo;
    }

    // ---- Cor e Icone (cabeçalhos, cartões e botões do menu lateral) — v16.25 ----------------

    public static readonly DependencyProperty CorProperty = DependencyProperty.RegisterAttached(
        "Cor", typeof(string), typeof(LayoutModerno), new PropertyMetadata("azul"));
    public static string GetCor(DependencyObject o) => (string)o.GetValue(CorProperty);
    public static void SetCor(DependencyObject o, string v) => o.SetValue(CorProperty, v);

    public static readonly DependencyProperty IconeProperty = DependencyProperty.RegisterAttached(
        "Icone", typeof(string), typeof(LayoutModerno), new PropertyMetadata(""));
    public static string GetIcone(DependencyObject o) => (string)o.GetValue(IconeProperty);
    public static void SetIcone(DependencyObject o, string v) => o.SetValue(IconeProperty, v);

    // v16.34: contador mostrado à direita num item do menu lateral (AdminTabItem).
    public static readonly DependencyProperty ContadorProperty = DependencyProperty.RegisterAttached(
        "Contador", typeof(string), typeof(LayoutModerno), new PropertyMetadata(""));
    public static string GetContador(DependencyObject o) => (string)o.GetValue(ContadorProperty);
    public static void SetContador(DependencyObject o, string v) => o.SetValue(ContadorProperty, v);

    public static readonly DependencyProperty SubtituloProperty = DependencyProperty.RegisterAttached(
        "Subtitulo", typeof(string), typeof(LayoutModerno), new PropertyMetadata(""));
    public static string GetSubtitulo(DependencyObject o) => (string)o.GetValue(SubtituloProperty);
    public static void SetSubtitulo(DependencyObject o, string v) => o.SetValue(SubtituloProperty, v);

    // ---- RecolherAbaixoDe (coluna lateral dos módulos) — v16.26 --------------------------
    // Num elemento colocado numa coluna de um Grid: quando o Grid fica mais estreito do que este
    // valor, o elemento esconde-se e a sua coluna (e a coluna de espaço a seguir) passa a 0;
    // volta a aparecer quando houver largura. Assim a lista nunca fica espremida.

    public static readonly DependencyProperty RecolherAbaixoDeProperty = DependencyProperty.RegisterAttached(
        "RecolherAbaixoDe", typeof(double), typeof(LayoutModerno), new PropertyMetadata(0.0, AoMudarRecolher));
    public static double GetRecolherAbaixoDe(DependencyObject o) => (double)o.GetValue(RecolherAbaixoDeProperty);
    public static void SetRecolherAbaixoDe(DependencyObject o, double v) => o.SetValue(RecolherAbaixoDeProperty, v);

    private static readonly DependencyProperty LarguraOriginalProperty = DependencyProperty.RegisterAttached(
        "LarguraOriginal", typeof(GridLength?), typeof(LayoutModerno), new PropertyMetadata(null));

    private static void AoMudarRecolher(DependencyObject o, DependencyPropertyChangedEventArgs e)
    {
        if (o is not FrameworkElement el) return;
        el.Loaded += (_, _) =>
        {
            if (el.Parent is not Grid g) return;
            g.SizeChanged -= AoRedimensionarGrid;
            g.SizeChanged += AoRedimensionarGrid;
            AplicarRecolher(g);
        };
    }

    private static void AoRedimensionarGrid(object sender, SizeChangedEventArgs e) => AplicarRecolher((Grid)sender);

    private static void AplicarRecolher(Grid g)
    {
        foreach (UIElement filho in g.Children)
        {
            if (filho is not FrameworkElement el) continue;
            var limite = GetRecolherAbaixoDe(el);
            if (limite <= 0) continue;
            var col = Grid.GetColumn(el);
            if (col >= g.ColumnDefinitions.Count) continue;
            var cd = g.ColumnDefinitions[col];
            var orig = (GridLength?)cd.GetValue(LarguraOriginalProperty);
            if (orig == null) { orig = cd.Width; cd.SetValue(LarguraOriginalProperty, orig); }
            var espaco = col + 1 < g.ColumnDefinitions.Count && g.ColumnDefinitions[col + 1].Width.IsAbsolute && g.ColumnDefinitions[col + 1].Width.Value <= 24
                ? g.ColumnDefinitions[col + 1] : (col > 0 && g.ColumnDefinitions[col - 1].Width.IsAbsolute && g.ColumnDefinitions[col - 1].Width.Value <= 24 ? g.ColumnDefinitions[col - 1] : null);
            if (espaco != null && espaco.GetValue(LarguraOriginalProperty) == null) espaco.SetValue(LarguraOriginalProperty, (GridLength?)espaco.Width);
            var mostrar = g.ActualWidth >= limite;
            el.Visibility = mostrar ? Visibility.Visible : Visibility.Collapsed;
            cd.Width = mostrar ? orig.Value : new GridLength(0);
            if (espaco != null) espaco.Width = mostrar ? ((GridLength?)espaco.GetValue(LarguraOriginalProperty))!.Value : new GridLength(0);
        }
    }

    // ---- PainelLateral (diálogos de inserção) — v16.30 / v16.31 ---------------------------
    // Numa Window: abre como painel encostado à direita do ecrã (sem moldura do Windows, com a
    // altura toda da área de trabalho, a deslizar da direita). O conteúdo da janela de onde foi
    // aberta passa a ocupar só o espaço à esquerda (como no mockup) e fica esbatido; ao fechar o
    // painel tudo volta ao que era. Esc fecha o painel (botão Cancelar com IsCancel).

    public static readonly DependencyProperty PainelLateralProperty = DependencyProperty.RegisterAttached(
        "PainelLateral", typeof(bool), typeof(LayoutModerno), new PropertyMetadata(false, AoMudarPainelLateral));
    public static bool GetPainelLateral(DependencyObject o) => (bool)o.GetValue(PainelLateralProperty);
    public static void SetPainelLateral(DependencyObject o, bool v) => o.SetValue(PainelLateralProperty, v);

    /// <summary>Largura do painel: ~40% do ecrã, entre 560 e 760 px.</summary>
    public static double LarguraPainel()
    {
        var area = SystemParameters.WorkArea;
        return Math.Round(Math.Clamp(area.Width * 0.4, Math.Min(560, area.Width), 760));
    }

    private static void AoMudarPainelLateral(DependencyObject o, DependencyPropertyChangedEventArgs e)
    {
        if (o is not Window w || e.NewValue is not true) return;
        w.WindowStyle = WindowStyle.None;
        w.ResizeMode = ResizeMode.NoResize;
        w.ShowInTaskbar = false;
        w.BorderThickness = new Thickness(1, 0, 0, 0);
        w.SetResourceReference(System.Windows.Controls.Control.BorderBrushProperty, "BrushBorder");
        w.SourceInitialized += (_, _) => PosicionarPainel(w);
        w.Loaded += (_, _) =>
        {
            PosicionarPainel(w);
            AbrirEspacoNaJanelaDeOrigem(w);
            var alvo = w.Left;
            var anim = new System.Windows.Media.Animation.DoubleAnimation(SystemParameters.WorkArea.Right, alvo, TimeSpan.FromMilliseconds(220))
            {
                EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut },
                FillBehavior = System.Windows.Media.Animation.FillBehavior.Stop
            };
            w.BeginAnimation(Window.LeftProperty, anim);
        };
    }

    private static void PosicionarPainel(Window w)
    {
        var area = SystemParameters.WorkArea;
        w.WindowStartupLocation = WindowStartupLocation.Manual;
        w.SizeToContent = SizeToContent.Manual;
        w.MinWidth = 0;
        w.MinHeight = 0;
        w.MaxHeight = area.Height;
        w.Width = LarguraPainel();
        w.Height = area.Height;
        w.Top = area.Top;
        w.Left = area.Right - w.Width;
    }

    private static void AbrirEspacoNaJanelaDeOrigem(Window painel)
    {
        var dono = painel.Owner;
        if (dono == null || dono.WindowState == WindowState.Minimized) return;

        // v16.32: a janela de origem já não é redimensionada (mudar o tamanho/estado de uma
        // janela maximizada deixava-a encolhida depois de fechar o painel). Em vez disso, o seu
        // conteúdo ganha uma margem à direita igual à parte tapada pelo painel e volta a
        // distribuir-se no espaço da esquerda; ao fechar, a margem original é reposta. A janela
        // continua maximizada (ou com o mesmo tamanho) do princípio ao fim.
        var area = SystemParameters.WorkArea;
        var inicioPainel = area.Right - painel.Width;
        var maximizada = dono.WindowState == WindowState.Maximized;
        var direita = maximizada ? area.Right : dono.Left + dono.ActualWidth;
        var tapado = direita - inicioPainel;
        var fundo = dono.Content as FrameworkElement;
        var margemOriginal = fundo?.Margin ?? new Thickness();
        var esquerdaOriginal = dono.Left;
        var moveu = false;

        if (tapado > 0)
        {
            var grande = maximizada || dono.ActualWidth > (area.Width - painel.Width) * 0.7;
            if (grande && fundo != null)
                fundo.Margin = new Thickness(margemOriginal.Left, margemOriginal.Top,
                    margemOriginal.Right + Math.Min(tapado, Math.Max(0, dono.ActualWidth - 200)), margemOriginal.Bottom);
            else if (!grande)
            {
                // Janela pequena (outro diálogo): só se desvia para a esquerda.
                dono.Left = Math.Max(area.Left, inicioPainel - dono.ActualWidth);
                moveu = true;
            }
        }

        var opacidade = fundo?.Opacity ?? 1;
        if (fundo != null) fundo.Opacity = 0.6;

        painel.Closed += (_, _) =>
        {
            if (fundo != null)
            {
                fundo.Opacity = opacidade;
                fundo.Margin = margemOriginal;
            }
            if (moveu) dono.Left = esquerdaOriginal;
        };
    }

    // ---- TextoBotao (botão do cabeçalho dos módulos) ---------------------------------------

    public static readonly DependencyProperty TextoBotaoProperty = DependencyProperty.RegisterAttached(
        "TextoBotao", typeof(string), typeof(LayoutModerno), new PropertyMetadata("🏠  Menu Principal"));

    public static string GetTextoBotao(DependencyObject o) => (string)o.GetValue(TextoBotaoProperty);
    public static void SetTextoBotao(DependencyObject o, string v) => o.SetValue(TextoBotaoProperty, v);

    // ---- Situacao -------------------------------------------------------------------------

    public static readonly DependencyProperty SituacaoProperty = DependencyProperty.RegisterAttached(
        "Situacao", typeof(bool), typeof(LayoutModerno), new PropertyMetadata(false, AoMudarSituacao));

    public static bool GetSituacao(DependencyObject o) => (bool)o.GetValue(SituacaoProperty);
    public static void SetSituacao(DependencyObject o, bool v) => o.SetValue(SituacaoProperty, v);

    private static void AoMudarSituacao(DependencyObject o, DependencyPropertyChangedEventArgs e)
    {
        if (o is not TextBlock t || e.NewValue is not true) return;
        t.Loaded += (_, _) =>
        {
            EscreverSituacao(t);
            var janela = Window.GetWindow(t);
            if (janela != null) janela.Activated += (_, _) => EscreverSituacao(t);
        };
    }

    private static void EscreverSituacao(TextBlock t)
    {
        var agora = DateTime.Now;
        t.Text = $"Situação a {agora.ToString("d 'de' MMMM 'de' yyyy", Pt)}  ·  atualizado às {agora:HH:mm}";
    }
}
