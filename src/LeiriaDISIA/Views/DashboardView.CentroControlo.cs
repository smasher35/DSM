using System.Windows;
using System.Windows.Threading;
using LeiriaDISIA.Services.Dashboard;
using Microsoft.Web.WebView2.Core;

namespace LeiriaDISIA.Views;

/// <summary>
/// v16.20/v16.21 — Dashboard moderno: página HTML gerada pela aplicação
/// (<see cref="CentroControloHtml"/>, com os dados de <see cref="CentroControloService"/>) mostrada
/// num WebView2 por cima da disposição clássica (gráficos LiveCharts), que continua igual por baixo.
///
/// Regras:
///  - a disposição vem de Administração → Aparência (<see cref="Services.AppSettingsService.DashboardDisposicao"/>):
///    "Automatica" (a página escolhe pela largura: Centro de Controlo, Normal ou Compacta), uma delas
///    fixa, ou "Classica" (só os gráficos anteriores);
///  - o botão "Vista clássica" da página mostra a disposição clássica até fechar a aplicação; o botão
///    "Dashboard moderno" no título repõe a moderna;
///  - o tema (claro/escuro) é o da aplicação: o botão de tema da página muda a aplicação inteira (v16.22);
///  - atualiza os dados a cada <see cref="IntervaloAtualizacao"/> sem recarregar a página;
///  - nunca é usado na captura do Dashboard para o Relatório Mensal (ver construtor).
/// Se o WebView2 Runtime não estiver disponível, fica simplesmente a disposição de sempre.
/// </summary>
public partial class DashboardView
{
    private static readonly TimeSpan IntervaloAtualizacao = TimeSpan.FromMinutes(5);

    private readonly DispatcherTimer _timerCentro = new() { Interval = IntervaloAtualizacao };
    private bool _centroPreparado;
    private bool _centroAtivo;
    private bool _centroIndisponivel;
    private bool _centroAIniciar;

    private void IniciarCentroControlo()
    {
        // A escolha da disposição pela largura é feita pela própria página (e refeita ao redimensionar).
        Loaded += (_, _) => AvaliarCentroControlo();
        Unloaded += (_, _) => _timerCentro.Stop();
        _timerCentro.Tick += async (_, _) => await AtualizarCentroControloAsync();
    }

    /// <summary>Dashboard moderno permitido pela configuração (e não escolhida a vista clássica nesta sessão).</summary>
    private static bool ModernoPermitido => Services.AppSettingsService.DashboardDisposicao != "Classica";
    private static bool ModernoPreferido => ModernoPermitido && !PreferenciasCentroControlo.PreferirVistaClassica;

    /// <summary>Modo passado à página: "auto", "larga", "normal" ou "compacta".</summary>
    private static string ModoPagina => Services.AppSettingsService.DashboardDisposicao switch
    {
        "CentroControlo" => "larga",
        "Normal" => "normal",
        "Compacta" => "compacta",
        _ => "auto"
    };

    private void AvaliarCentroControlo()
    {
        if (_centroIndisponivel) return;

        if (ModernoPreferido)
            _ = MostrarCentroControloAsync();
        else if (_centroAtivo)
            MostrarVistaClassica();

        BtnCentroControlo.Visibility = ModernoPermitido && !_centroAtivo && !_centroAIniciar ? Visibility.Visible : Visibility.Collapsed;
    }

    private async Task MostrarCentroControloAsync()
    {
        if (_centroAtivo || _centroAIniciar) return;
        _centroAIniciar = true;
        try
        {
            var escuro = PreferenciasCentroControlo.TemaEscuro;
            if (!_centroPreparado)
            {
                // Fundo da própria WebView igual ao da página, para não haver um "clarão" ao abrir.
                WebCentro.DefaultBackgroundColor = escuro
                    ? System.Drawing.Color.FromArgb(10, 18, 34)
                    : System.Drawing.Color.FromArgb(238, 242, 247);
                await WebCentro.EnsureCoreWebView2Async();
                WebCentro.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
                WebCentro.CoreWebView2.Settings.IsZoomControlEnabled = false;
                WebCentro.CoreWebView2.Settings.AreDevToolsEnabled = false;
                WebCentro.CoreWebView2.Settings.IsStatusBarEnabled = false;
                WebCentro.CoreWebView2.WebMessageReceived += WebCentro_MensagemRecebida;
                _centroPreparado = true;
            }

            // A vista clássica pode ter sido escolhida enquanto o WebView2 arrancava.
            if (!ModernoPreferido) return;

            var json = new CentroControloService(App.Db).GerarJson();
            WebCentro.NavigateToString(CentroControloHtml.Construir(json, escuro, ModoPagina));

            WebCentro.Visibility = Visibility.Visible;
            ScrollFhd.Visibility = Visibility.Collapsed;
            ScrollUhd.Visibility = Visibility.Collapsed;
            PainelTitulo.Visibility = Visibility.Collapsed;
            _centroAtivo = true;
            _timerCentro.Start();
        }
        catch (Exception ex)
        {
            // Ex.: WebView2 Runtime não instalado — fica a disposição de sempre, sem interromper nada.
            _centroIndisponivel = true;
            System.Diagnostics.Debug.WriteLine($"Centro de Controlo indisponível: {ex.Message}");
            MostrarVistaClassica();
        }
        finally
        {
            _centroAIniciar = false;
            BtnCentroControlo.Visibility = ModernoPermitido && !_centroAtivo && !_centroIndisponivel
                ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void MostrarVistaClassica()
    {
        _centroAtivo = false;
        _timerCentro.Stop();
        WebCentro.Visibility = Visibility.Collapsed;
        PainelTitulo.Visibility = Visibility.Visible;
        AplicarResolucao(uhd: true);
    }

    private async Task AtualizarCentroControloAsync()
    {
        if (!_centroAtivo || WebCentro.CoreWebView2 == null) return;
        try
        {
            var json = new CentroControloService(App.Db).GerarJson();
            await WebCentro.CoreWebView2.ExecuteScriptAsync($"window.atualizar && window.atualizar({json});");
        }
        catch (Exception ex)
        {
            // Uma falha pontual (ex.: base de dados ocupada) não deve interromper o ecrã: tenta na próxima vez.
            System.Diagnostics.Debug.WriteLine($"Centro de Controlo: falha ao atualizar ({ex.Message})");
        }
    }

    private void WebCentro_MensagemRecebida(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        string? mensagem;
        try { mensagem = e.TryGetWebMessageAsString(); }
        catch { return; }

        if (mensagem == "classica")
        {
            PreferenciasCentroControlo.PreferirVistaClassica = true;
            MostrarVistaClassica();
            BtnCentroControlo.Visibility = ModernoPermitido ? Visibility.Visible : Visibility.Collapsed;
        }
        else if (mensagem is "tema:escuro" or "tema:claro")
        {
            PreferenciasCentroControlo.TemaEscuro = mensagem == "tema:escuro";
        }
    }

    /// <summary>v16.22: chamado pela janela principal quando o tema da aplicação muda. Com o
    /// Dashboard moderno ativo, a página muda de tema sozinha (sem recarregar); devolve false
    /// quando é a vista clássica que está visível, para a janela principal a recriar (os gráficos
    /// LiveCharts têm cores definidas no código).</summary>
    public bool AplicarTemaSemRecriar(Services.TemaAplicacao tema)
    {
        if (!_centroAtivo || WebCentro.CoreWebView2 == null) return false;
        var escuro = tema == Services.TemaAplicacao.Escuro;
        WebCentro.DefaultBackgroundColor = escuro
            ? System.Drawing.Color.FromArgb(10, 18, 34)
            : System.Drawing.Color.FromArgb(238, 242, 247);
        _ = WebCentro.CoreWebView2.ExecuteScriptAsync(
            $"window.definirTema && window.definirTema('{(escuro ? "escuro" : "claro")}');");
        return true;
    }

    private void BtnCentroControlo_Click(object sender, RoutedEventArgs e)
    {
        PreferenciasCentroControlo.PreferirVistaClassica = false;
        _ = MostrarCentroControloAsync();
    }
}
