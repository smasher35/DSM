using System.IO;
using System.Windows;

namespace LeiriaDISIA.Services;

public enum TemaAplicacao
{
    Claro,
    Escuro
}

/// <summary>
/// Permite alternar entre o tema Claro e Escuro em tempo de execução, e recorda a
/// preferência do utilizador entre sessões (ficheiro de texto simples, sem necessidade
/// de alterar o esquema da base de dados).
/// </summary>
public static class ThemeService
{
    private static readonly string CaminhoPreferencia = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "LeiriaDISIA", "tema.txt");

    public static TemaAplicacao TemaAtual { get; private set; } = TemaAplicacao.Claro;

    /// <summary>Evento disparado quando o tema muda</summary>
    public static event EventHandler<TemaAplicacao>? TemaMudou;

    /// <summary>Lê a preferência gravada (se existir) e aplica-a. A chamar uma vez, no arranque da aplicação.</summary>
    public static void AplicarTemaGuardado()
    {
        var tema = TemaAplicacao.Claro;
        try
        {
            if (File.Exists(CaminhoPreferencia))
            {
                var texto = File.ReadAllText(CaminhoPreferencia).Trim();
                if (Enum.TryParse<TemaAplicacao>(texto, out var lido)) tema = lido;
            }
        }
        catch
        {
            // Se a leitura falhar por qualquer razão, mantém-se o tema claro por omissão.
        }

        Aplicar(tema, guardarPreferencia: false);
    }

    /// <summary>Caminho (relativo à aplicação) da paleta de cores de cada tema.</summary>
    public static Uri UriPaleta(TemaAplicacao tema) => new(
        tema == TemaAplicacao.Escuro ? "pack://application:,,,/Themes/CoresEscuro.xaml" : "pack://application:,,,/Themes/CoresClaro.xaml",
        UriKind.Absolute);

    /// <summary>Nova instância da paleta de um tema — usada, por exemplo, para forçar o tema
    /// claro numa vista específica (janela de login, captura do Dashboard para o relatório).</summary>
    public static ResourceDictionary CriarPaleta(TemaAplicacao tema) => new() { Source = UriPaleta(tema) };

    private static bool EhPaleta(ResourceDictionary d)
    {
        var origem = d.Source?.OriginalString ?? "";
        return origem.EndsWith("CoresClaro.xaml") || origem.EndsWith("CoresEscuro.xaml") || origem.EndsWith("DarkTheme.xaml");
    }

    /// <summary>Aplica o tema indicado de imediato e (por omissão) grava-o para sessões futuras.</summary>
    /// <remarks>v16.22: só a PALETA de cores é trocada (CoresClaro.xaml ↔ CoresEscuro.xaml). Os
    /// estilos (ModernTheme.xaml) ficam sempre carregados e leem as cores com DynamicResource,
    /// por isso a mudança chega a todas as janelas, abertas ou não, sem recriar nada.</remarks>
    public static void Aplicar(TemaAplicacao tema, bool guardarPreferencia = true)
    {
        var mudou = tema != TemaAtual;
        TemaAtual = tema;

        var dicionarios = Application.Current.Resources.MergedDictionaries;
        var posicao = -1;
        for (var i = dicionarios.Count - 1; i >= 0; i--)
        {
            if (!EhPaleta(dicionarios[i])) continue;
            dicionarios.RemoveAt(i);
            posicao = i;
        }

        // A paleta fica antes dos estilos (ModernTheme.xaml), na mesma posição de sempre.
        var paleta = CriarPaleta(tema);
        if (posicao >= 0 && posicao <= dicionarios.Count) dicionarios.Insert(posicao, paleta);
        else dicionarios.Add(paleta);

        // Ajusta também o tema nativo do ModernWpf (afeta controlos como ComboBox, DatePicker, etc.)
        ModernWpf.ThemeManager.Current.ApplicationTheme =
            tema == TemaAplicacao.Escuro ? ModernWpf.ApplicationTheme.Dark : ModernWpf.ApplicationTheme.Light;

        // Barras de título das janelas já abertas
        if (mudou) TitleBarService.AplicarATodas();

        // Dispara o evento para notificar que o tema mudou
        if (mudou || !guardarPreferencia) TemaMudou?.Invoke(null, tema);

        if (guardarPreferencia)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(CaminhoPreferencia)!);
                File.WriteAllText(CaminhoPreferencia, tema.ToString());
            }
            catch
            {
                // A preferência não é crítica: se não for possível gravar, o tema
                // continua a ser aplicado normalmente nesta sessão.
            }
        }
    }
}
