using System.Windows;
using System.Windows.Media.Effects;

namespace LeiriaDISIA.Services;

/// <summary>
/// v16.41 — Enquanto uma janela com dono (diálogo modal ou painel lateral) está aberta, o
/// conteúdo da janela de onde foi aberta fica desfocado e esbatido, para não se confundir com o
/// ecrã onde se está a inserir/editar. Ao fechar, repõe exatamente o efeito e a opacidade que lá
/// estavam (funciona também com diálogos abertos a partir de outros diálogos).
/// Chamado para todas as janelas a partir de App.AoCarregarJanela.
/// </summary>
public static class FundoDesfocado
{
    public static void Aplicar(Window janela)
    {
        if (janela.Left < -10000 || janela.Top < -10000) return; // janelas auxiliares fora do ecrã (capturas)
        if (janela.Owner is not { IsVisible: true } dono) return;
        if (dono.WindowState == WindowState.Minimized) return;
        if (dono.Content is not UIElement fundo) return;
        if (fundo.Effect is BlurEffect) return; // já desfocado por outro diálogo

        var efeitoAnterior = fundo.Effect;
        var opacidadeAnterior = fundo.Opacity;
        fundo.Effect = new BlurEffect { Radius = 7, KernelType = KernelType.Gaussian, RenderingBias = RenderingBias.Performance };
        fundo.Opacity = Math.Min(opacidadeAnterior, 0.7);

        janela.Closed += (_, _) =>
        {
            fundo.Effect = efeitoAnterior;
            fundo.Opacity = opacidadeAnterior;
        };
    }
}
