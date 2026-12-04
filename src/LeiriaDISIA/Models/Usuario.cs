using System.ComponentModel.DataAnnotations.Schema;

namespace LeiriaDISIA.Models;

public enum PerfilUtilizador
{
    Administrador,
    Utilizador,

    /// <summary>Acesso só de leitura: pode consultar a informação de todos os módulos (Escolas,
    /// Intervenções, Equipamentos, Pedidos, etc.), mas os botões de inserir/editar/eliminar ficam
    /// desativados — e, tal como um Utilizador comum, sem acesso nenhum ao menu Administração (ver
    /// Views/MainWindow.xaml.cs). Pensado para dar acesso de consulta a alguém sem lhe dar
    /// capacidade de alterar dados - por exemplo, quando a aplicação passar a suportar vários
    /// utilizadores em simultâneo (ver Services/SessaoAtual.PodeEditar).</summary>
    Guest
}

/// <summary>
/// Conta de acesso à aplicação. Palavras-passe nunca são guardadas em texto simples
/// (ver <see cref="Services.PasswordHasher"/>).
/// </summary>
public class Usuario
{
    public int Id { get; set; }

    public string NomeUtilizador { get; set; } = string.Empty; // login
    public string NomeCompleto { get; set; } = string.Empty;
    public string? Email { get; set; }

    public string PasswordHash { get; set; } = string.Empty;
    public string PasswordSalt { get; set; } = string.Empty;

    public PerfilUtilizador Perfil { get; set; } = PerfilUtilizador.Utilizador;
    public bool Ativo { get; set; } = true;

    /// <summary>Verdadeiro quando a password atual é temporária (definida por um administrador
    /// através de "Repor Password" — ver Views/AdministracaoWindow.xaml.cs) e ainda não foi
    /// trocada pelo próprio utilizador. Enquanto estiver a true, o login (ver Views/LoginWindow.xaml.cs)
    /// força a apresentação da janela de alteração obrigatória (Views/AlterarPasswordObrigatorioWindow)
    /// antes de dar acesso normal à aplicação.</summary>
    public bool PrecisaAlterarPassword { get; set; } = false;

    /// <summary>Nº de tentativas de login falhadas consecutivas desde o último login bem-sucedido
    /// (ou desde a criação da conta). Reposto a 0 sempre que o login tem sucesso. Quando atinge o
    /// limite configurado em Administração → Segurança, a conta é automaticamente marcada
    /// <see cref="Ativo"/> = false (ver Views/LoginWindow.xaml.cs) - só um administrador a pode
    /// reativar depois, em Administração → Utilizadores.</summary>
    public int TentativasFalhadasConsecutivas { get; set; } = 0;

    /// <summary>
    /// Caminho relativo à pasta de avatares, ou null se sem avatar personalizado.
    /// Formato: "avatares/{UserId}.png"
    /// </summary>
    public string? CaminhoAvatar { get; set; }

    public DateTime DataCriacao { get; set; } = DateTime.Now;
    public DateTime? UltimoLogin { get; set; }

    // ---- v16.34: textos para os cartões de utilizador (Administração) — não gravados ----

    [NotMapped]
    public string Iniciais
    {
        get
        {
            var partes = (string.IsNullOrWhiteSpace(NomeCompleto) ? NomeUtilizador : NomeCompleto)
                .Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (partes.Length == 0) return "?";
            var ini = partes.Length == 1 ? partes[0][..Math.Min(2, partes[0].Length)] : $"{partes[0][0]}{partes[^1][0]}";
            return ini.ToUpperInvariant();
        }
    }

    [NotMapped] public string LinhaPerfil => $"@{NomeUtilizador} · {Perfil switch { PerfilUtilizador.Administrador => "Administrador", PerfilUtilizador.Guest => "Consulta", _ => "Utilizador" }}";
    [NotMapped] public string EstadoTexto => Ativo ? "Ativo" : "Inativo";

    [NotMapped]
    public string UltimoAcessoTexto => UltimoLogin is not { } d
        ? "Último acesso: nunca entrou"
        : d.Date == DateTime.Today ? $"Último acesso: hoje, {d:HH:mm}"
        : d.Date == DateTime.Today.AddDays(-1) ? $"Último acesso: ontem, {d:HH:mm}"
        : $"Último acesso: {d:dd-MM-yyyy HH:mm}";

    /// <summary>Cor do cartão: por perfil, cinzento quando inativo.</summary>
    [NotMapped]
    public string CorCartao => !Ativo ? "cinza" : Perfil switch
    {
        PerfilUtilizador.Administrador => "indigo",
        PerfilUtilizador.Guest => "ambar",
        _ => "turquesa"
    };
}
