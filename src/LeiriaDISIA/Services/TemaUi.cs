using System.Windows;

namespace LeiriaDISIA.Services;

/// <summary>
/// v16.22 — Ajuda para elementos criados no código: em vez de copiar uma cor do tema no momento
/// (que ficava "presa" ao tema em que a janela foi aberta), liga a propriedade à chave da paleta,
/// tal como {DynamicResource} no XAML. Assim acompanha a troca entre tema claro e escuro.
/// </summary>
internal static class TemaUi
{
    public static T ComCor<T>(this T elemento, DependencyProperty propriedade, string chave) where T : FrameworkElement
    {
        elemento.SetResourceReference(propriedade, chave);
        return elemento;
    }
}
