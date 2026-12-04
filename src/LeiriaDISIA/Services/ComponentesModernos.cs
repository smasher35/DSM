using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using FontFamily = System.Windows.Media.FontFamily;
using Panel = System.Windows.Controls.Panel;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using Orientation = System.Windows.Controls.Orientation;
using VerticalAlignment = System.Windows.VerticalAlignment;

namespace LeiriaDISIA.Services;

/// <summary>
/// v16.25 — Componentes visuais do novo layout (ver o canvas "DSM — Propostas de layout").
/// Todos são construídos em código, sem templates XAML, e leem as cores do tema com
/// SetResourceReference, para acompanharem a troca entre tema claro e escuro.
/// </summary>
public static class CoresDestaque
{
    // Cores de categoria, iguais nos dois temas (como no Dashboard moderno).
    public const string Azul = "#2563EB", Turquesa = "#0EA5B7", Verde = "#16A34A", Ambar = "#D97706",
        Vermelho = "#DC2626", Roxo = "#7C3AED", Rosa = "#DB2777", Indigo = "#4F46E5", Cinza = "#64748B", Laranja = "#EA580C";

    public static Color Cor(string? hexOuNome)
    {
        var hex = (hexOuNome ?? "").Trim().ToLowerInvariant() switch
        {
            "azul" => Azul, "turquesa" => Turquesa, "verde" => Verde, "ambar" or "âmbar" => Ambar,
            "vermelho" => Vermelho, "roxo" => Roxo, "rosa" => Rosa, "indigo" or "índigo" => Indigo,
            "cinza" => Cinza, "laranja" => Laranja, _ => hexOuNome
        };
        try { return (Color)ColorConverter.ConvertFromString(string.IsNullOrWhiteSpace(hex) ? Azul : hex)!; }
        catch { return (Color)ColorConverter.ConvertFromString(Azul)!; }
    }

    public static SolidColorBrush Pincel(string? cor, byte alfa = 255)
    {
        var c = Cor(cor);
        var b = new SolidColorBrush(Color.FromArgb(alfa, c.R, c.G, c.B));
        b.Freeze();
        return b;
    }
}

/// <summary>Ícone de linha da fonte do Windows (Segoe Fluent Icons no Windows 11; Segoe MDL2
/// Assets no Windows 10). Use <c>Nome</c> com um dos nomes de <see cref="Glifos"/>.
/// Para trocar um ícone em toda a aplicação, basta mudar o código aqui.</summary>
public class Icone : TextBlock
{
    public static readonly Dictionary<string, string> Glifos = new(StringComparer.OrdinalIgnoreCase)
    {
        ["casa"] = "", ["escola"] = "", ["agrupamento"] = "", ["pedido"] = "",
        ["intervencao"] = "", ["disia"] = "", ["computador"] = "", ["portatil"] = "",
        ["impressora"] = "", ["wifi"] = "", ["rede"] = "", ["projetor"] = "",
        ["abatido"] = "", ["recolhido"] = "", ["comunicacoes"] = "", ["contacto"] = "",
        ["relatorio"] = "", ["definicoes"] = "", ["pessoas"] = "", ["escudo"] = "",
        ["bd"] = "", ["paleta"] = "", ["cpu"] = "", ["mail"] = "", ["upload"] = "",
        ["download"] = "", ["relogio"] = "", ["calendario"] = "", ["pin"] = "",
        ["telefone"] = "", ["check"] = "", ["alerta"] = "", ["grafico"] = "",
        ["rota"] = "", ["lupa"] = "", ["mais"] = "", ["editar"] = "",
        ["historico"] = "", ["camara"] = "", ["cadeado"] = "", ["livro"] = "",
        ["estrela"] = "", ["tendencia"] = "", ["camadas"] = "", ["filtro"] = "",
        ["lista"] = "", ["grelha"] = "", ["mapa"] = "", ["imagem"] = "",
        ["raio"] = "", ["fechar"] = "", ["sair"] = "", ["disco"] = "", ["euro"] = "",
        ["alunos"] = "", ["obras"] = "",
    };

    public static readonly DependencyProperty NomeProperty = DependencyProperty.Register(
        nameof(Nome), typeof(string), typeof(Icone), new PropertyMetadata("", (o, _) => ((Icone)o).Atualizar()));

    public string Nome { get => (string)GetValue(NomeProperty); set => SetValue(NomeProperty, value); }

    public Icone()
    {
        FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        FontSize = 16;
        VerticalAlignment = VerticalAlignment.Center;
        HorizontalAlignment = HorizontalAlignment.Center;
        TextAlignment = TextAlignment.Center;
    }

    private void Atualizar() => Text = Glifos.TryGetValue(Nome ?? "", out var g) ? g : "";
}

/// <summary>Ícone dentro de um quadrado arredondado: com gradiente da cor (texto branco) ou,
/// com <c>Suave=True</c>, com fundo translúcido e o ícone na cor.</summary>
public class IconeTile : Border
{
    public static readonly DependencyProperty NomeProperty = DependencyProperty.Register(
        nameof(Nome), typeof(string), typeof(IconeTile), new PropertyMetadata("", Mudou));
    public static readonly DependencyProperty CorProperty = DependencyProperty.Register(
        nameof(Cor), typeof(string), typeof(IconeTile), new PropertyMetadata("azul", Mudou));
    public static readonly DependencyProperty TamanhoProperty = DependencyProperty.Register(
        nameof(Tamanho), typeof(double), typeof(IconeTile), new PropertyMetadata(38.0, Mudou));
    public static readonly DependencyProperty SuaveProperty = DependencyProperty.Register(
        nameof(Suave), typeof(bool), typeof(IconeTile), new PropertyMetadata(false, Mudou));

    public string Nome { get => (string)GetValue(NomeProperty); set => SetValue(NomeProperty, value); }
    public string Cor { get => (string)GetValue(CorProperty); set => SetValue(CorProperty, value); }
    public double Tamanho { get => (double)GetValue(TamanhoProperty); set => SetValue(TamanhoProperty, value); }
    public bool Suave { get => (bool)GetValue(SuaveProperty); set => SetValue(SuaveProperty, value); }

    private readonly Icone _icone = new();

    public IconeTile()
    {
        Child = _icone;
        VerticalAlignment = VerticalAlignment.Center;
        Atualizar();
    }

    private static void Mudou(DependencyObject o, DependencyPropertyChangedEventArgs e) => ((IconeTile)o).Atualizar();

    private void Atualizar()
    {
        Width = Height = Tamanho;
        CornerRadius = new CornerRadius(Math.Round(Tamanho * 0.29));
        _icone.Nome = Nome;
        _icone.FontSize = Math.Round(Tamanho * 0.47);
        var c = CoresDestaque.Cor(Cor);
        if (Suave)
        {
            Background = CoresDestaque.Pincel(Cor, 0x24);
            _icone.Foreground = CoresDestaque.Pincel(Cor);
            Effect = null;
        }
        else
        {
            var g = new LinearGradientBrush(c, Color.FromArgb(0xCC, c.R, c.G, c.B), 45);
            g.Freeze();
            Background = g;
            _icone.Foreground = Brushes.White;
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            { Color = c, BlurRadius = 10, ShadowDepth = 2, Opacity = 0.3 };
        }
    }
}

/// <summary>Número do cabeçalho de um módulo: ícone a cor, valor grande, rótulo e barra de
/// progresso (0 a 1). Pensado para o fundo azul-marinho do cabeçalho (texto branco).</summary>
public class KpiHero : Border
{
    public static readonly DependencyProperty ValorProperty = DependencyProperty.Register(
        nameof(Valor), typeof(string), typeof(KpiHero), new PropertyMetadata("—", Mudou));
    public static readonly DependencyProperty RotuloProperty = DependencyProperty.Register(
        nameof(Rotulo), typeof(string), typeof(KpiHero), new PropertyMetadata("", Mudou));
    public static readonly DependencyProperty IconeProperty = DependencyProperty.Register(
        nameof(Icone), typeof(string), typeof(KpiHero), new PropertyMetadata("grafico", Mudou));
    public static readonly DependencyProperty CorProperty = DependencyProperty.Register(
        nameof(Cor), typeof(string), typeof(KpiHero), new PropertyMetadata("turquesa", Mudou));
    public static readonly DependencyProperty ProgressoProperty = DependencyProperty.Register(
        nameof(Progresso), typeof(double), typeof(KpiHero), new PropertyMetadata(-1.0, Mudou));

    public string Valor { get => (string)GetValue(ValorProperty); set => SetValue(ValorProperty, value); }
    public string Rotulo { get => (string)GetValue(RotuloProperty); set => SetValue(RotuloProperty, value); }
    public string Icone { get => (string)GetValue(IconeProperty); set => SetValue(IconeProperty, value); }
    public string Cor { get => (string)GetValue(CorProperty); set => SetValue(CorProperty, value); }
    /// <summary>0 a 1; negativo esconde a barra.</summary>
    public double Progresso { get => (double)GetValue(ProgressoProperty); set => SetValue(ProgressoProperty, value); }

    /// <summary>Sinónimo de <see cref="Valor"/>: permite que o código que antes escrevia num
    /// TextBlock (<c>TxtCardX.Text = …</c>) continue igual depois de o cartão passar a KpiHero.</summary>
    public string Text { get => Valor; set => Valor = value; }

    /// <summary>Terceira linha opcional, mais pequena (ex.: nome da escola ou da categoria).</summary>
    public string Detalhe { get => _detalhe.Text; set { _detalhe.Text = value; _detalhe.Visibility = string.IsNullOrEmpty(value) ? Visibility.Collapsed : Visibility.Visible; } }

    /// <summary>Visibilidade da linha <see cref="Detalhe"/>.</summary>
    public Visibility DetalheVisibility { get => _detalhe.Visibility; set => _detalhe.Visibility = value; }

    private readonly IconeTile _tile = new() { Tamanho = 34 };
    private readonly TextBlock _valor = new() { FontSize = 22, FontWeight = FontWeights.ExtraBold, Foreground = Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _rotulo = new() { FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis };
    private string? _dicaAuto;
    private readonly TextBlock _detalhe = new() { FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis, Visibility = Visibility.Collapsed, Opacity = 0.9 };
    private readonly Border _trilho = new() { Height = 3, CornerRadius = new CornerRadius(2), Margin = new Thickness(0, 5, 0, 0), Background = CoresDestaque.Pincel("#FFFFFF", 0x1F) };
    private readonly Border _barra = new() { CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left };

    public KpiHero()
    {
        Background = CoresDestaque.Pincel("#FFFFFF", 0x12);
        BorderBrush = CoresDestaque.Pincel("#FFFFFF", 0x1F);
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(12);
        Padding = new Thickness(10, 8, 12, 8);
        MinWidth = 140;
        _rotulo.SetResourceReference(TextBlock.ForegroundProperty, "BrushHeroSubtexto");
        _trilho.Child = _barra;
        var texto = new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        texto.SetValue(TextElement.ForegroundProperty, Brushes.White);
        texto.Children.Add(_valor);
        texto.Children.Add(_rotulo);
        texto.Children.Add(_detalhe);
        texto.Children.Add(_trilho);
        var dp = new DockPanel();
        DockPanel.SetDock(_tile, Dock.Left);
        dp.Children.Add(_tile);
        dp.Children.Add(texto);
        Child = dp;
        _trilho.SizeChanged += (_, _) => AjustarBarra();
        Atualizar();
    }

    private static void Mudou(DependencyObject o, DependencyPropertyChangedEventArgs e) => ((KpiHero)o).Atualizar();

    private void Atualizar()
    {
        _tile.Nome = Icone;
        _tile.Cor = Cor;
        _valor.Text = Valor;
        _rotulo.Text = Rotulo;
        // Dica automática "valor rótulo", a não ser que o XAML tenha definido uma própria.
        if (ToolTip == null || (ToolTip is string t && t == _dicaAuto))
        {
            _dicaAuto = string.IsNullOrEmpty(Rotulo) ? null : $"{Valor} {Rotulo}";
            ToolTip = _dicaAuto;
        }
        _barra.Background = CoresDestaque.Pincel(Cor);
        _trilho.Visibility = Progresso < 0 ? Visibility.Collapsed : Visibility.Visible;
        AjustarBarra();
    }

    private void AjustarBarra() =>
        _barra.Width = Math.Max(0, _trilho.ActualWidth * Math.Clamp(Progresso, 0, 1));
}

/// <summary>Lista de barras horizontais (nome, valor, barra proporcional) — "por agrupamento",
/// "por tipo", etc. Preenche-se em código com <see cref="Definir"/>.</summary>
public class BarrasHorizontais : StackPanel
{
    public void Definir(IEnumerable<(string Nome, double Valor, string Cor)> itens, string? sufixo = null, Func<double, string>? formatar = null)
    {
        Children.Clear();
        var lista = itens.ToList();
        var max = lista.Count == 0 ? 1 : Math.Max(1, lista.Max(i => i.Valor));
        foreach (var (nome, valor, cor) in lista)
        {
            var g = new System.Windows.Controls.Grid { Margin = new Thickness(0, 0, 0, 7) };
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition());
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var t = new TextBlock { Text = nome, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = nome };
            t.SetResourceReference(TextBlock.ForegroundProperty, "BrushTextPrimary");
            var v = new TextBlock { Text = (formatar?.Invoke(valor) ?? valor.ToString("0")) + (sufixo ?? ""), FontSize = 12, FontWeight = FontWeights.Bold, Margin = new Thickness(8, 0, 0, 0) };
            v.SetResourceReference(TextBlock.ForegroundProperty, "BrushHeading");
            System.Windows.Controls.Grid.SetColumn(v, 1);
            var trilho = new System.Windows.Controls.Grid { Height = 7, Margin = new Thickness(0, 3, 0, 0), ClipToBounds = true };
            trilho.SetResourceReference(Panel.BackgroundProperty, "BrushSurfaceAlt");
            var pct = Math.Clamp(valor / max, 0, 1);
            trilho.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(pct, GridUnitType.Star) });
            trilho.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - pct, GridUnitType.Star) });
            var c = CoresDestaque.Cor(cor);
            var cheia = new Border { CornerRadius = new CornerRadius(4), Background = new LinearGradientBrush(c, Color.FromArgb(0xAA, c.R, c.G, c.B), 0) };
            trilho.Children.Add(cheia);
            System.Windows.Controls.Grid.SetRow(trilho, 1);
            System.Windows.Controls.Grid.SetColumnSpan(trilho, 2);
            g.Children.Add(t);
            g.Children.Add(v);
            g.Children.Add(trilho);
            Children.Add(g);
        }
    }
}

/// <summary>Gráfico de colunas simples (ex.: intervenções por mês). <see cref="Definir"/> com
/// rótulo e valor de cada coluna; <c>destaque</c> pinta uma delas a turquesa.</summary>
public class ColunasSimples : System.Windows.Controls.Grid
{
    public void Definir(IEnumerable<(string Rotulo, double Valor)> itens, int destaque = -1, string cor = "azul")
    {
        Children.Clear();
        ColumnDefinitions.Clear();
        var lista = itens.ToList();
        var max = lista.Count == 0 ? 1 : Math.Max(1, lista.Max(i => i.Valor));
        for (var i = 0; i < lista.Count; i++)
        {
            ColumnDefinitions.Add(new ColumnDefinition());
            var (rot, val) = lista[i];
            var cel = new DockPanel { Margin = new Thickness(2, 0, 2, 0), LastChildFill = true };
            var r = new TextBlock { Text = rot, FontSize = 10, HorizontalAlignment = HorizontalAlignment.Center };
            r.SetResourceReference(TextBlock.ForegroundProperty, "BrushTextSecondary");
            DockPanel.SetDock(r, Dock.Bottom);
            cel.Children.Add(r);
            var coluna = new System.Windows.Controls.Grid { VerticalAlignment = VerticalAlignment.Stretch };
            coluna.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1 - val / max, GridUnitType.Star) });
            coluna.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            coluna.RowDefinitions.Add(new RowDefinition { Height = new GridLength(Math.Max(val / max, 0.02), GridUnitType.Star) });
            var v = new TextBlock { Text = val > 0 ? val.ToString("0") : "", FontSize = 10, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center };
            v.SetResourceReference(TextBlock.ForegroundProperty, "BrushTextSecondary");
            SetRow(v, 1);
            var c = CoresDestaque.Cor(i == destaque ? "turquesa" : cor);
            var barra = new Border { CornerRadius = new CornerRadius(4, 4, 2, 2), Background = new LinearGradientBrush(c, Color.FromArgb(0x99, c.R, c.G, c.B), 90), ToolTip = $"{rot}: {val:0}" };
            SetRow(barra, 2);
            coluna.Children.Add(v);
            coluna.Children.Add(barra);
            cel.Children.Add(coluna);
            SetColumn(cel, i);
            Children.Add(cel);
        }
    }
}

/// <summary>Pequeno bloco "valor + rótulo" com ícone suave, para grelhas de resumo dentro de cartões.</summary>
public class MiniStat : Border
{
    public static readonly DependencyProperty ValorProperty = DependencyProperty.Register(
        nameof(Valor), typeof(string), typeof(MiniStat), new PropertyMetadata("—", Mudou));
    public static readonly DependencyProperty RotuloProperty = DependencyProperty.Register(
        nameof(Rotulo), typeof(string), typeof(MiniStat), new PropertyMetadata("", Mudou));
    public static readonly DependencyProperty IconeProperty = DependencyProperty.Register(
        nameof(Icone), typeof(string), typeof(MiniStat), new PropertyMetadata("", Mudou));
    public static readonly DependencyProperty CorProperty = DependencyProperty.Register(
        nameof(Cor), typeof(string), typeof(MiniStat), new PropertyMetadata("azul", Mudou));

    public string Valor { get => (string)GetValue(ValorProperty); set => SetValue(ValorProperty, value); }
    public string Rotulo { get => (string)GetValue(RotuloProperty); set => SetValue(RotuloProperty, value); }
    public string Icone { get => (string)GetValue(IconeProperty); set => SetValue(IconeProperty, value); }
    public string Cor { get => (string)GetValue(CorProperty); set => SetValue(CorProperty, value); }

    private readonly IconeTile _tile = new() { Tamanho = 30, Suave = true, Margin = new Thickness(0, 0, 9, 0) };
    private readonly TextBlock _v = new() { FontSize = 19, FontWeight = FontWeights.ExtraBold };
    private readonly TextBlock _r = new() { FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis };

    public MiniStat()
    {
        CornerRadius = new CornerRadius(11);
        Padding = new Thickness(10, 8, 10, 8);
        SetResourceReference(BackgroundProperty, "BrushSurfaceAlt");
        _v.SetResourceReference(TextBlock.ForegroundProperty, "BrushHeading");
        _r.SetResourceReference(TextBlock.ForegroundProperty, "BrushTextSecondary");
        var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        sp.Children.Add(_v);
        sp.Children.Add(_r);
        var dp = new DockPanel();
        DockPanel.SetDock(_tile, Dock.Left);
        dp.Children.Add(_tile);
        dp.Children.Add(sp);
        Child = dp;
        Atualizar();
    }

    private static void Mudou(DependencyObject o, DependencyPropertyChangedEventArgs e) => ((MiniStat)o).Atualizar();

    private void Atualizar()
    {
        _v.Text = Valor;
        _r.Text = Rotulo;
        _tile.Nome = Icone;
        _tile.Cor = Cor;
        _tile.Visibility = string.IsNullOrEmpty(Icone) ? Visibility.Collapsed : Visibility.Visible;
    }
}
