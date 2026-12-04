using System.Collections;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using LeiriaDISIA.Models;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using Orientation = System.Windows.Controls.Orientation;
using VerticalAlignment = System.Windows.VerticalAlignment;
using Button = System.Windows.Controls.Button;
using ListBox = System.Windows.Controls.ListBox;
using TextBox = System.Windows.Controls.TextBox;

namespace LeiriaDISIA.Services;

/// <summary>
/// v16.31 — Moldura dos diálogos em painel lateral (Recolha, Contacto, Abate, Ligação,
/// Intervenção rápida), igual ao mockup: cabeçalho escuro com ícone, título, subtítulo, botão de
/// fechar e indicador de passos; corpo com deslocamento; rodapé fixo com uma dica à esquerda e os
/// botões à direita. O aspeto está no estilo implícito em Themes/ModernTheme.xaml.
/// </summary>
public class PainelGaveta : ContentControl
{
    public static readonly DependencyProperty TituloProperty = DependencyProperty.Register(nameof(Titulo), typeof(string), typeof(PainelGaveta), new PropertyMetadata(""));
    public static readonly DependencyProperty SubtituloProperty = DependencyProperty.Register(nameof(Subtitulo), typeof(string), typeof(PainelGaveta), new PropertyMetadata(""));
    public static readonly DependencyProperty IconeProperty = DependencyProperty.Register(nameof(Icone), typeof(string), typeof(PainelGaveta), new PropertyMetadata(""));
    public static readonly DependencyProperty CorProperty = DependencyProperty.Register(nameof(Cor), typeof(string), typeof(PainelGaveta), new PropertyMetadata("roxo"));
    public static readonly DependencyProperty DicaProperty = DependencyProperty.Register(nameof(Dica), typeof(string), typeof(PainelGaveta), new PropertyMetadata(""));
    public static readonly DependencyProperty AcoesProperty = DependencyProperty.Register(nameof(Acoes), typeof(object), typeof(PainelGaveta), new PropertyMetadata(null));
    public static readonly DependencyProperty PassosProperty = DependencyProperty.Register(nameof(Passos), typeof(string), typeof(PainelGaveta), new PropertyMetadata("", (o, _) => ((PainelGaveta)o).DesenharPassos()));
    public static readonly DependencyProperty PassoAtualProperty = DependencyProperty.Register(nameof(PassoAtual), typeof(int), typeof(PainelGaveta), new PropertyMetadata(1, (o, _) => ((PainelGaveta)o).DesenharPassos()));

    public string Titulo { get => (string)GetValue(TituloProperty); set => SetValue(TituloProperty, value); }
    public string Subtitulo { get => (string)GetValue(SubtituloProperty); set => SetValue(SubtituloProperty, value); }
    public string Icone { get => (string)GetValue(IconeProperty); set => SetValue(IconeProperty, value); }
    public string Cor { get => (string)GetValue(CorProperty); set => SetValue(CorProperty, value); }
    /// <summary>Texto curto no rodapé, à esquerda dos botões.</summary>
    public string Dica { get => (string)GetValue(DicaProperty); set => SetValue(DicaProperty, value); }
    /// <summary>Botões do rodapé (normalmente um StackPanel com Cancelar e Guardar).</summary>
    public object? Acoes { get => GetValue(AcoesProperty); set => SetValue(AcoesProperty, value); }
    /// <summary>Nomes dos passos separados por ";" (ex.: "Escola;Equipamento;Estado").</summary>
    public string Passos { get => (string)GetValue(PassosProperty); set => SetValue(PassosProperty, value); }
    /// <summary>Passo em curso (1 = primeiro). Os anteriores aparecem concluídos (turquesa).</summary>
    public int PassoAtual { get => (int)GetValue(PassoAtualProperty); set => SetValue(PassoAtualProperty, value); }

    private UniformGrid? _passos;

    public PainelGaveta() => Focusable = false;

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        if (GetTemplateChild("PART_Fechar") is Button fechar)
            fechar.Click += (_, _) => Window.GetWindow(this)?.Close();
        _passos = GetTemplateChild("PART_Passos") as UniformGrid;
        DesenharPassos();
    }

    private static Color Argb(uint argb) => Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);

    private void DesenharPassos()
    {
        if (_passos == null) return;
        _passos.Children.Clear();
        var nomes = (Passos ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        _passos.Visibility = nomes.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        for (var i = 0; i < nomes.Length; i++)
        {
            var n = i + 1;
            var feito = n < PassoAtual;
            var atual = n == PassoAtual;

            var fundo = feito ? Argb(0xFF2AB7CA) : atual ? Argb(0x38FFFFFF) : Argb(0x16FFFFFF);
            var texto = feito ? Argb(0xFF082032) : atual ? Colors.White : Argb(0xB4FFFFFF);
            var circulo = feito ? Argb(0xFF082032) : atual ? Colors.White : Argb(0x33FFFFFF);
            var numero = feito ? Colors.White : atual ? Argb(0xFF0F2A44) : Colors.White;

            var bola = new Border
            {
                Width = 20, Height = 20, CornerRadius = new CornerRadius(10), Background = new SolidColorBrush(circulo),
                Child = new TextBlock
                {
                    Text = n.ToString(), FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(numero),
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                }
            };
            var linha = new StackPanel { Orientation = Orientation.Horizontal };
            linha.Children.Add(bola);
            linha.Children.Add(new TextBlock
            {
                Text = nomes[i], Margin = new Thickness(8, 0, 0, 0), FontSize = 12, FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(texto), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis
            });
            _passos.Children.Add(new Border
            {
                Background = new SolidColorBrush(fundo), CornerRadius = new CornerRadius(9), Padding = new Thickness(9, 7, 9, 7),
                Margin = new Thickness(0, 0, i < nomes.Length - 1 ? 8 : 0, 0), Child = linha,
                BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(atual ? Argb(0x66FFFFFF) : Colors.Transparent)
            });
        }
    }
}

/// <summary>
/// v16.31 — Escolha de um valor numa fila de "pastilhas" (em vez de uma ComboBox), como o estado
/// no mockup da recolha. Tem a mesma forma de uso de uma ComboBox: <c>ItemsSource</c>,
/// <c>SelectedItem</c>, <c>Text</c> e o evento <c>SelectionChanged</c>. Um valor que não esteja
/// na lista (ex.: estado antigo gravado à mão) é acrescentado como mais uma pastilha.
/// </summary>
public class SeletorPastilhas : WrapPanel
{
    /// <summary>Ícone de cada valor conhecido (o nome é o de <see cref="Icone.Glifos"/>).</summary>
    public static readonly Dictionary<string, string> IconesPadrao = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Pendente"] = "relogio", ["Em Reparação"] = "definicoes", ["Aguarda Entrega"] = "recolhido", ["Entregue"] = "check",
        ["Abatido"] = "abatido", ["Cancelado"] = "fechar", ["Cancelada"] = "fechar", ["Em Espera"] = "relogio", ["EmEspera"] = "relogio",
        ["Em Análise"] = "lupa", ["Fechada"] = "check", ["EmProgresso"] = "raio", ["Ativa"] = "check", ["Inativa"] = "fechar",
        ["Pendente de Instalação"] = "relogio", ["Pendente de Integração"] = "camadas", ["Fibra"] = "raio", ["ADSL"] = "telefone",
        ["4G/5G"] = "wifi", ["Satélite"] = "rede", ["Outro"] = "mais", ["Doado"] = "pessoas", ["Reciclado"] = "camadas",
        ["Em processo de abate"] = "relogio",
    };

    private readonly string _grupo = Guid.NewGuid().ToString("N");
    private readonly List<object> _itens = new();
    private object? _selecionado;
    private bool _aConstruir;

    public event EventHandler? SelectionChanged;

    public SeletorPastilhas() => Orientation = Orientation.Horizontal;

    private IEnumerable? _fonte;
    public IEnumerable? ItemsSource
    {
        get => _fonte;
        set
        {
            _fonte = value;
            _itens.Clear();
            if (value != null) foreach (var i in value) _itens.Add(i);
            if (_selecionado != null && !_itens.Any(i => Igual(i, _selecionado))) _itens.Add(_selecionado);
            Construir();
        }
    }

    public object? SelectedItem
    {
        get => _selecionado;
        set
        {
            if (Igual(value, _selecionado)) return;
            var existente = value == null ? null : _itens.FirstOrDefault(i => Igual(i, value));
            if (value != null && existente == null) { _itens.Add(value); existente = value; }
            _selecionado = existente;
            Construir();
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Valor escolhido como texto (para quem usava uma ComboBox editável).</summary>
    public string Text
    {
        get => _selecionado?.ToString() ?? "";
        set => SelectedItem = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static bool Igual(object? a, object? b) =>
        a is string sa && b is string sb ? string.Equals(sa, sb, StringComparison.OrdinalIgnoreCase) : Equals(a, b);

    /// <summary>"EmProgresso" → "Em Progresso" (valores de enumerados).</summary>
    public static string Rotulo(object item)
    {
        var t = item.ToString() ?? "";
        return item is Enum ? Regex.Replace(t, "(?<=[a-zà-ú])(?=[A-Z])", " ") : t;
    }

    private void Construir()
    {
        _aConstruir = true;
        Children.Clear();
        foreach (var item in _itens)
        {
            var conteudo = new StackPanel { Orientation = Orientation.Horizontal };
            if (IconesPadrao.TryGetValue(item.ToString() ?? "", out var icone))
                conteudo.Children.Add(new Icone { Nome = icone, FontSize = 12, Margin = new Thickness(0, 0, 6, 0) });
            conteudo.Children.Add(new TextBlock { Text = Rotulo(item), VerticalAlignment = VerticalAlignment.Center });

            var rb = new RadioButton { Content = conteudo, GroupName = _grupo, Tag = item, Margin = new Thickness(0, 0, 6, 6), IsChecked = Igual(item, _selecionado) };
            rb.SetResourceReference(StyleProperty, "FiltroPastilha");
            rb.Checked += (s, _) =>
            {
                if (_aConstruir || s is not RadioButton r) return;
                _selecionado = r.Tag;
                SelectionChanged?.Invoke(this, EventArgs.Empty);
            };
            Children.Add(rb);
        }
        _aConstruir = false;
    }
}

/// <summary>
/// v16.31 — Escolha de escola dos painéis laterais: com uma escola escolhida mostra um cartão com
/// o nome, um resumo (ex.: "2 recolhas a aguardar entrega nesta escola") e o botão "Trocar"; sem
/// escola mostra a pesquisa (nome, localidade ou código GEPE) e a lista filtrada.
/// </summary>
public class SeletorEscola : Border
{
    private readonly Border _cartao = new();
    private readonly IconeTile _icone = new() { Tamanho = 40 };
    private readonly TextBlock _nome = new() { FontSize = 13.5, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _resumo = new() { FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
    private readonly Button _trocar = new() { Padding = new Thickness(12, 5, 12, 5), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
    private readonly StackPanel _pesquisa = new();
    private readonly TextBox _termo = new() { ToolTip = "Pesquisar por nome, localidade ou código GEPE" };
    private readonly ListBox _lista = new() { Height = 220, Margin = new Thickness(0, 6, 0, 0) };
    private readonly TextBlock _semEscola = new() { FontSize = 11.5, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap };

    private List<Escola> _escolas = new();
    private Escola? _selecionada;

    public event EventHandler? SelectionChanged;

    public SeletorEscola()
    {
        // Cartão da escola escolhida
        var grelha = new Grid();
        grelha.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grelha.ColumnDefinitions.Add(new ColumnDefinition());
        grelha.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var textos = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        _nome.SetResourceReference(TextBlock.ForegroundProperty, "BrushTextPrimary");
        _resumo.SetResourceReference(TextBlock.ForegroundProperty, "BrushTextMuted");
        textos.Children.Add(_nome);
        textos.Children.Add(_resumo);
        Grid.SetColumn(textos, 1);
        var trocar = new StackPanel { Orientation = Orientation.Horizontal };
        trocar.Children.Add(new Icone { Nome = "lupa", FontSize = 12, Margin = new Thickness(0, 0, 6, 0) });
        trocar.Children.Add(new TextBlock { Text = "Trocar", FontWeight = FontWeights.SemiBold });
        _trocar.Content = trocar;
        _trocar.Click += (_, _) => { SelectedItem = null; _termo.Focus(); };
        Grid.SetColumn(_trocar, 2);
        grelha.Children.Add(_icone);
        grelha.Children.Add(textos);
        grelha.Children.Add(_trocar);
        _cartao.Child = grelha;
        _cartao.CornerRadius = new CornerRadius(12);
        _cartao.BorderThickness = new Thickness(1.5);
        _cartao.Padding = new Thickness(10);
        _cartao.SetResourceReference(BorderBrushProperty, "BrushAccent");
        _cartao.SetResourceReference(BackgroundProperty, "BrushSurfaceAlt");

        // Pesquisa e lista
        _termo.SetResourceReference(StyleProperty, "SearchTextBox");
        _termo.TextChanged += (_, _) => Filtrar();
        _lista.SelectionChanged += (_, _) =>
        {
            if (_lista.SelectedItem is ListBoxItem { Tag: Escola e }) SelectedItem = e;
        };
        _semEscola.SetResourceReference(TextBlock.ForegroundProperty, "BrushTextMuted");
        _pesquisa.Children.Add(_termo);
        _pesquisa.Children.Add(_lista);
        _pesquisa.Children.Add(_semEscola);

        var raiz = new Grid();
        raiz.Children.Add(_cartao);
        raiz.Children.Add(_pesquisa);
        Child = raiz;
        Atualizar();
    }

    /// <summary>Texto por baixo do nome da escola escolhida.</summary>
    public string Resumo { get => _resumo.Text; set => _resumo.Text = value; }

    /// <summary>Texto por baixo da lista quando não há escola escolhida (ex.: "Opcional").</summary>
    public string TextoSemEscola { get => _semEscola.Text; set { _semEscola.Text = value; _semEscola.Visibility = string.IsNullOrEmpty(value) ? Visibility.Collapsed : Visibility.Visible; } }

    /// <summary>Quando falso, a escola fica fixa (ex.: a editar uma recolha já registada).</summary>
    public bool PodeTrocar { get => _trocar.Visibility == Visibility.Visible; set => _trocar.Visibility = value ? Visibility.Visible : Visibility.Collapsed; }

    public IEnumerable<Escola>? ItemsSource
    {
        get => _escolas;
        set { _escolas = value?.ToList() ?? new(); Filtrar(); }
    }

    public Escola? SelectedItem
    {
        get => _selecionada;
        set
        {
            if (ReferenceEquals(value, _selecionada)) return;
            _selecionada = value;
            Atualizar();
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void Atualizar()
    {
        var tem = _selecionada != null;
        _cartao.Visibility = tem ? Visibility.Visible : Visibility.Collapsed;
        _pesquisa.Visibility = tem ? Visibility.Collapsed : Visibility.Visible;
        if (!tem) { _lista.SelectedItem = null; return; }
        _nome.Text = _selecionada!.Nome;
        _icone.Nome = _selecionada.IconeTipo;
        _icone.Cor = _selecionada.CorTipo;
    }

    private void Filtrar()
    {
        var termo = _termo.Text.Trim();
        var filtradas = string.IsNullOrEmpty(termo)
            ? _escolas
            : _escolas.Where(e => e.Nome.Contains(termo, StringComparison.OrdinalIgnoreCase)
                                  || (e.Localidade ?? "").Contains(termo, StringComparison.OrdinalIgnoreCase)
                                  || (e.CodGEPE?.ToString() ?? "").Contains(termo, StringComparison.OrdinalIgnoreCase)).ToList();
        _lista.Items.Clear();
        foreach (var e in filtradas)
        {
            var linha = new DockPanel();
            var tile = new IconeTile { Tamanho = 26, Suave = true, Nome = e.IconeTipo, Cor = e.CorTipo, Margin = new Thickness(0, 0, 10, 0) };
            DockPanel.SetDock(tile, Dock.Left);
            var txt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            txt.Children.Add(new TextBlock { Text = e.Nome, FontWeight = FontWeights.SemiBold });
            var sub = new TextBlock { Text = string.Join("  ·  ", new[] { e.Localidade, e.Agrupamento?.Abreviatura ?? e.Agrupamento?.Nome }.Where(s => !string.IsNullOrWhiteSpace(s))), FontSize = 11 };
            sub.SetResourceReference(TextBlock.ForegroundProperty, "BrushTextMuted");
            if (sub.Text.Length > 0) txt.Children.Add(sub);
            linha.Children.Add(tile);
            linha.Children.Add(txt);
            _lista.Items.Add(new ListBoxItem { Content = linha, Tag = e, Padding = new Thickness(6, 5, 6, 5) });
        }
    }
}

/// <summary>v16.31 — Uma linha das listas de equipamento dos painéis laterais (Recolha e Abate).</summary>
public class LinhaEquipamentoGaveta
{
    public required Equipamento Equipamento { get; init; }
    public bool Disponivel { get; init; } = true;
    /// <summary>Texto à direita, ex.: "já recolhido".</summary>
    public string Nota { get; init; } = "";

    public string Titulo => $"{Equipamento.Marca} {Equipamento.Modelo}".Trim() is { Length: > 0 } t ? t : Equipamento.Tipo;
    public string Subtitulo => string.Join("  ·  ", new[]
    {
        Equipamento.Tipo,
        string.IsNullOrWhiteSpace(Equipamento.NumeroSerie) ? null : "S/N " + Equipamento.NumeroSerie,
        string.IsNullOrWhiteSpace(Equipamento.NumeroInventario) ? null : "Inv. " + Equipamento.NumeroInventario
    }.Where(s => !string.IsNullOrWhiteSpace(s)));
    public string Icone => IconeEquipamento.Para(Equipamento.Tipo);
    public string Cor => IconeEquipamento.CorPara(Equipamento.Tipo);

    public bool Corresponde(string termo) =>
        string.IsNullOrWhiteSpace(termo)
        || (Equipamento.NumeroSerie ?? "").Contains(termo, StringComparison.OrdinalIgnoreCase)
        || (Equipamento.NumeroInventario ?? "").Contains(termo, StringComparison.OrdinalIgnoreCase)
        || Titulo.Contains(termo, StringComparison.OrdinalIgnoreCase)
        || (Equipamento.Tipo ?? "").Contains(termo, StringComparison.OrdinalIgnoreCase);
}

/// <summary>v16.31 — Ícone e cor de cada tipo de equipamento.</summary>
public static class IconeEquipamento
{
    public static string Para(string? tipo)
    {
        var t = (tipo ?? "").ToLowerInvariant();
        if (t.Contains("portát") || t.Contains("portat") || t.Contains("tablet")) return "portatil";
        if (t.Contains("impressora")) return "impressora";
        if (t.Contains("projetor") || t.Contains("quadro") || t.Contains("painel")) return "projetor";
        if (t.Contains("access") || t.Contains("antena")) return "wifi";
        if (t.Contains("router") || t.Contains("switch") || t.Contains("gateway")) return "rede";
        if (t.Contains("câmara") || t.Contains("camara")) return "camara";
        return "computador";
    }

    public static string CorPara(string? tipo) => Para(tipo) switch
    {
        "portatil" => "turquesa",
        "impressora" => "laranja",
        "projetor" => "ambar",
        "wifi" or "rede" => "verde",
        "camara" => "vermelho",
        _ => "indigo"
    };
}

/// <summary>v16.34 — Faixa colorida em gradiente (topo dos cartões de utilizador).</summary>
public class FaixaGradiente : Border
{
    public static readonly DependencyProperty CorProperty = DependencyProperty.Register(nameof(Cor), typeof(string), typeof(FaixaGradiente),
        new PropertyMetadata("azul", (o, _) => ((FaixaGradiente)o).Atualizar()));
    public string Cor { get => (string)GetValue(CorProperty); set => SetValue(CorProperty, value); }

    public FaixaGradiente() => Atualizar();

    private void Atualizar()
    {
        var c = CoresDestaque.Cor(Cor);
        Background = new LinearGradientBrush(c, Color.FromArgb(0x90, c.R, c.G, c.B), 0);
    }
}

/// <summary>v16.34 — Círculo com as iniciais (avatar dos cartões de utilizador).</summary>
public class AvatarIniciais : Border
{
    public static readonly DependencyProperty CorProperty = DependencyProperty.Register(nameof(Cor), typeof(string), typeof(AvatarIniciais),
        new PropertyMetadata("azul", (o, _) => ((AvatarIniciais)o).Atualizar()));
    public static readonly DependencyProperty TextoProperty = DependencyProperty.Register(nameof(Texto), typeof(string), typeof(AvatarIniciais),
        new PropertyMetadata("", (o, _) => ((AvatarIniciais)o).Atualizar()));
    public string Cor { get => (string)GetValue(CorProperty); set => SetValue(CorProperty, value); }
    public string Texto { get => (string)GetValue(TextoProperty); set => SetValue(TextoProperty, value); }

    private readonly TextBlock _txt = new() { FontSize = 17, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

    public AvatarIniciais()
    {
        Width = Height = 58;
        CornerRadius = new CornerRadius(29);
        BorderThickness = new Thickness(3);
        SetResourceReference(BackgroundProperty, "BrushCard");
        Child = _txt;
        Atualizar();
    }

    private void Atualizar()
    {
        _txt.Text = Texto;
        _txt.Foreground = CoresDestaque.Pincel(Cor);
        BorderBrush = CoresDestaque.Pincel(Cor);
    }
}

/// <summary>v16.43 — Barra única dividida em segmentos proporcionais (peso de cada valor), com
/// cantos arredondados e o detalhe de cada segmento na dica. Usada nas colunas laterais dos módulos
/// (obsolescência, sistemas operativos, armazenamento…).</summary>
public class BarraSegmentada : Border
{
    private readonly Grid _interior = new();

    public BarraSegmentada()
    {
        Height = 12;
        CornerRadius = new CornerRadius(6);
        ClipToBounds = true;
        Child = _interior;
        SizeChanged += (_, _) => Clip = new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight), 6, 6);
    }

    public void Definir(IEnumerable<(string Nome, double Valor, string Cor)> segmentos)
    {
        var lista = segmentos.Where(s => s.Valor > 0).ToList();
        var total = lista.Sum(s => s.Valor);
        _interior.Children.Clear();
        _interior.ColumnDefinitions.Clear();
        Visibility = total <= 0 ? Visibility.Collapsed : Visibility.Visible;
        for (var i = 0; i < lista.Count; i++)
        {
            _interior.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(lista[i].Valor, GridUnitType.Star) });
            var seg = new Border
            {
                Background = CoresDestaque.Pincel(lista[i].Cor),
                Margin = new Thickness(0, 0, i < lista.Count - 1 ? 2 : 0, 0),
                ToolTip = $"{lista[i].Nome}: {lista[i].Valor:0} ({lista[i].Valor * 100 / total:0}%)"
            };
            Grid.SetColumn(seg, i);
            _interior.Children.Add(seg);
        }
    }
}
