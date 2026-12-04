using System.Windows;
using System.Windows.Controls;

namespace LeiriaDISIA.Services;

/// <summary>
/// v16.23 — Garante que nenhuma janela de diálogo fica maior do que o ecrã.
///
/// Várias janelas de edição foram desenhadas para monitores grandes (ex.: Escola com 1764 px de
/// largura e mínimo de 1480 px, Equipamento com 1607 px). Num portátil, ou com a escala do Windows
/// a 125%/150%, ficavam mais largas ou mais altas do que a área de trabalho e os botões de baixo
/// ou da direita ("Guardar", "Cancelar") ficavam fora do ecrã.
///
/// Só atua quando é mesmo preciso: reduz a janela à área de trabalho, centra-a, e envolve o
/// conteúdo numa área com deslocamento, mantendo o conteúdo no tamanho para que foi desenhado
/// (nada é espremido nem cortado — passa a ser possível deslocar até lá). Em monitores onde a
/// janela já cabe, nada muda.
/// </summary>
public static class LayoutEcra
{
    private const double Folga = 16;

    public static void AjustarAoEcra(Window janela)
    {
        if (janela.WindowState != WindowState.Normal) return;
        if (janela.Left < -10000 || janela.Top < -10000) return; // janelas auxiliares fora do ecrã (capturas)
        if (janela.WindowStyle == WindowStyle.None) return;
        if (LayoutModerno.GetPainelLateral(janela)) return; // já ocupa a altura do ecrã, encostado à direita

        var area = SystemParameters.WorkArea;
        var maxL = area.Width - Folga;
        var maxA = area.Height - Folga;
        var largaDemais = janela.ActualWidth > maxL + 0.5;
        var altaDemais = janela.ActualHeight > maxA + 0.5;
        if (!largaDemais && !altaDemais) return;

        // O conteúdo mantém o tamanho com que foi desenhado e passa a poder ser deslocado.
        if (janela.Content is FrameworkElement conteudo && janela.Content is not ScrollViewer)
        {
            var largura = conteudo.ActualWidth;
            var altura = conteudo.ActualHeight;
            janela.Content = null;
            if (largaDemais) conteudo.MinWidth = Math.Max(conteudo.MinWidth, largura);
            if (altaDemais) conteudo.MinHeight = Math.Max(conteudo.MinHeight, altura);
            janela.Content = new ScrollViewer
            {
                Content = conteudo,
                HorizontalScrollBarVisibility = largaDemais ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Focusable = false
            };
        }

        janela.SizeToContent = SizeToContent.Manual;
        if (largaDemais)
        {
            janela.MinWidth = Math.Min(janela.MinWidth, maxL);
            janela.Width = maxL;
        }
        if (altaDemais)
        {
            janela.MinHeight = Math.Min(janela.MinHeight, maxA);
            if (janela.MaxHeight > maxA) janela.MaxHeight = maxA;
            janela.Height = maxA;
        }

        janela.Left = area.Left + (area.Width - janela.Width) / 2;
        janela.Top = area.Top + (area.Height - (double.IsNaN(janela.Height) ? janela.ActualHeight : janela.Height)) / 2;
    }
}
