using System.Windows;
using System.Windows.Input;
using LeiriaDISIA.Services;
using Microsoft.EntityFrameworkCore;

namespace LeiriaDISIA.Views;

public partial class LoginWindow : Window
{
    public LoginWindow()
    {
        InitializeComponent();

        // A janela de login usa sempre o tema claro, seja qual for o tema global: a paleta clara
        // é carregada só nesta janela e tem prioridade sobre a da aplicação (v16.22).
        Resources.MergedDictionaries.Add(ThemeService.CriarPaleta(TemaAplicacao.Claro));

        // v16.34: as credenciais iniciais (admin / admin123) só aparecem numa base de dados nova —
        // quando a única conta é a inicial e nunca foi usada. Depois do primeiro acesso, ou logo
        // que exista outra conta, deixam de ser mostradas.
        try
        {
            var contas = App.Db.Usuarios.Take(2).ToList();
            PainelCredenciaisIniciais.Visibility = contas.Count == 1 && contas[0].NomeUtilizador == "admin" && contas[0].UltimoLogin == null
                ? Visibility.Visible : Visibility.Collapsed;
        }
        catch { PainelCredenciaisIniciais.Visibility = Visibility.Collapsed; }

        var versao = AppSettingsService.VersaoApp;
        TxtVersao.Text = string.IsNullOrWhiteSpace(versao) ? "" : versao;

        TxtUtilizador.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; FocarPassword(); } };
        Loaded += (_, _) => { TxtUtilizador.Focus(); AtualizarCapsLock(); };
    }

    private void FocarPassword()
    {
        if (TxtPasswordVisivel.Visibility == Visibility.Visible) TxtPasswordVisivel.Focus();
        else TxtPassword.Focus();
    }

    private void Janela_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // Sem barra de título: arrasta-se a janela clicando em qualquer zona vazia.
        if (e.ButtonState == MouseButtonState.Pressed) { try { DragMove(); } catch (InvalidOperationException) { } }
    }

    private void Minimizar_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Fechar_Click(object sender, RoutedEventArgs e) => Close();

    private void Campo_KeyUp(object sender, KeyEventArgs e) => AtualizarCapsLock();

    private void AtualizarCapsLock() =>
        AvisoCapsLock.Visibility = Keyboard.IsKeyToggled(Key.CapsLock) ? Visibility.Visible : Visibility.Collapsed;

    private void TxtPassword_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) Entrar_Click(sender, e);
    }

    /// <summary>Alterna entre a PasswordBox mascarada e a TextBox sem máscara (ver comentário em
    /// LoginWindow.xaml) — sincroniza o texto no momento da troca, para nunca perder o que já
    /// tinha sido escrito, e mantém o foco e a posição do cursor no fim do texto, tal como
    /// aconteceria se a pessoa continuasse a escrever sem trocar de campo.</summary>
    private void MostrarPassword_Click(object sender, RoutedEventArgs e)
    {
        var aMostrarAgora = TxtPasswordVisivel.Visibility != Visibility.Visible;

        if (aMostrarAgora)
        {
            TxtPasswordVisivel.Text = TxtPassword.Password;
            TxtPassword.Visibility = Visibility.Collapsed;
            TxtPasswordVisivel.Visibility = Visibility.Visible;
            TxtPasswordVisivel.Focus();
            TxtPasswordVisivel.CaretIndex = TxtPasswordVisivel.Text.Length;
            IconeOlho.Text = "\uED1A"; // olho riscado
            BtnMostrarPassword.ToolTip = "Ocultar palavra-passe";
        }
        else
        {
            TxtPassword.Password = TxtPasswordVisivel.Text;
            TxtPasswordVisivel.Visibility = Visibility.Collapsed;
            TxtPassword.Visibility = Visibility.Visible;
            TxtPassword.Focus();
            IconeOlho.Text = "\uE7B3"; // olho
            BtnMostrarPassword.ToolTip = "Mostrar palavra-passe";
        }
    }

    /// <summary>Lê a palavra-passe da caixa atualmente visível — qualquer uma das duas pode ter
    /// sido a última a ser editada, consoante a pessoa ter alternado a meio de a escrever.</summary>
    private string ObterPassword() =>
        TxtPasswordVisivel.Visibility == Visibility.Visible ? TxtPasswordVisivel.Text : TxtPassword.Password;

    private void Entrar_Click(object sender, RoutedEventArgs e)
    {
        PainelErro.Visibility = Visibility.Collapsed;

        var nomeUtilizador = TxtUtilizador.Text.Trim();
        var password = ObterPassword();

        if (string.IsNullOrWhiteSpace(nomeUtilizador) || string.IsNullOrWhiteSpace(password))
        {
            MostrarErro("Indique o utilizador e a palavra-passe.");
            return;
        }

        var utilizador = App.Db.Usuarios.FirstOrDefault(u => u.NomeUtilizador == nomeUtilizador);

        // Cada motivo de falha é registado em Auditoria com um detalhe diferente (ver
        // Administração → Auditoria) - "utilizador" no registo é sempre o nome introduzido no
        // formulário, mesmo quando não corresponde a nenhuma conta real, para se conseguir ver em
        // auditoria tentativas de login com nomes de utilizador inexistentes.
        if (utilizador == null)
        {
            AuditoriaService.Registar("Login", "Falha", "Utilizador não encontrado.", nomeUtilizador);
            MostrarErro("Utilizador ou palavra-passe inválidos.");
            return;
        }

        if (!utilizador.Ativo)
        {
            AuditoriaService.Registar("Login", "Falha", "Conta inativa/bloqueada.", nomeUtilizador);
            MostrarErro("Utilizador ou palavra-passe inválidos.");
            return;
        }

        if (!PasswordHasher.Validar(password, utilizador.PasswordHash, utilizador.PasswordSalt))
        {
            // Bloqueio automático (Administração → Segurança, "Tentativas de Login") - reutiliza o
            // campo Ativo já existente (0 = desativado): ao atingir o limite configurado, a conta
            // fica Inativa e só um administrador a pode reativar, em Administração → Utilizadores.
            utilizador.TentativasFalhadasConsecutivas++;
            var limite = AppSettingsService.TentativasLoginMaximo;
            var detalheFalha = "Password incorreta.";

            if (limite > 0 && utilizador.TentativasFalhadasConsecutivas >= limite)
            {
                utilizador.Ativo = false;
                detalheFalha += $" Conta bloqueada automaticamente após {utilizador.TentativasFalhadasConsecutivas} tentativas falhadas consecutivas.";
            }

            App.Db.SaveChanges();
            AuditoriaService.Registar("Login", "Falha", detalheFalha, nomeUtilizador);
            MostrarErro("Utilizador ou palavra-passe inválidos.");
            return;
        }

        // "Repor Password" (Administração → Utilizadores) marca a conta assim - a autenticação em
        // si já foi validada acima com a password temporária, mas o acesso normal só é dado depois
        // de o próprio utilizador a substituir por uma da sua escolha (ver
        // AlterarPasswordObrigatorioWindow, que bloqueia o fecho até isso acontecer).
        if (utilizador.PrecisaAlterarPassword)
        {
            var janelaAlterarPassword = new AlterarPasswordObrigatorioWindow(utilizador) { Owner = this };
            janelaAlterarPassword.ShowDialog();
            // ShowDialog só retorna quando a password foi alterada com sucesso (a janela impede o
            // fecho por qualquer outra via - ver o Closing dessa janela), por isso não é preciso
            // verificar aqui o resultado nem interromper o login.
        }

        utilizador.UltimoLogin = DateTime.Now;
        utilizador.TentativasFalhadasConsecutivas = 0;
        App.Db.SaveChanges();
        AuditoriaService.Registar("Login", "Sucesso", utilizador: nomeUtilizador);

        SessaoAtual.UtilizadorLogado = utilizador;
        DialogResult = true;
        Close();
    }

    private void MostrarErro(string mensagem)
    {
        TxtErro.Text = mensagem;
        PainelErro.Visibility = Visibility.Visible;
    }
}
