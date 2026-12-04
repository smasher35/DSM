using System.Windows;
using System.Windows.Controls;
using LeiriaDISIA.Models;
using Microsoft.EntityFrameworkCore;
using LeiriaDISIA.Services;

namespace LeiriaDISIA.Views;

public partial class ContactoEditWindow : Window
{
    private readonly Contacto? _existente;
    public bool Sucesso { get; private set; }

    public ContactoEditWindow(Contacto? contacto)
    {
        InitializeComponent();

        // Perfil Guest (Services/SessaoAtual.PodeEditar): não pode criar/editar/eliminar
        // registos - fecha-se logo a seguir a abrir, com um aviso, em vez de deixar o
        // formulário aberto só para descobrir mais tarde que não consegue gravar nada.
        if (LeiriaDISIA.Services.PermissoesService.BloquearAberturaSeGuest(this)) return;

        _existente = contacto;

        var escolas = App.Db.Escolas.Include(e => e.Agrupamento)
            .Where(e => e.Estado != EstadosEscola.Desativada).OrderBy(e => e.Nome).ToList();
        SelEscola.ItemsSource = escolas;
        SelEscola.SelectionChanged += (_, _) => { AtualizarResumoEscola(); AtualizarPassos(); };

        if (contacto != null)
        {
            Gaveta.Titulo = "Editar Contacto";
            TxtNome.Text = contacto.Nome;
            SelEscola.SelectedItem = escolas.FirstOrDefault(x => x.Id == contacto.EscolaId);
            TxtEntidadeExterna.Text = contacto.EntidadeExterna;
            TxtFuncao.Text = contacto.Funcao;
            TxtTelefone.Text = contacto.Telefone;
            TxtTelemovel.Text = contacto.Telemovel;
            TxtEmail.Text = contacto.Email;
            TxtObservacoes.Text = contacto.Observacoes;
        }
        AtualizarPassos();
        Loaded += (_, _) => TxtNome.Focus();
    }

    private void Campo_Changed(object sender, TextChangedEventArgs e) => AtualizarPassos();

    private void AtualizarPassos()
    {
        if (Gaveta == null || SelEscola == null || TxtEntidadeExterna == null) return;
        Gaveta.PassoAtual = string.IsNullOrWhiteSpace(TxtNome.Text) ? 1
            : SelEscola.SelectedItem == null && string.IsNullOrWhiteSpace(TxtEntidadeExterna.Text) ? 2 : 3;
    }

    private void AtualizarResumoEscola()
    {
        if (SelEscola.SelectedItem is not Escola escola) return;
        var outros = App.Db.Contactos.Count(c => c.EscolaId == escola.Id && (_existente == null || c.Id != _existente.Id));
        SelEscola.Resumo = outros switch
        {
            0 => "Ainda sem contactos registados nesta escola",
            1 => "Já tem 1 outro contacto registado",
            _ => $"Já tem {outros} outros contactos registados"
        };
    }

    private void Cancelar_Click(object sender, RoutedEventArgs e)
    {
        Sucesso = false;
        Close();
    }

    private void Guardar_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(TxtNome.Text))
        {
            MessageBox.Show("Indique o nome do contacto.", "Dados incompletos", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        Contacto contacto;
        if (_existente == null)
        {
            contacto = new Contacto();
            App.Db.Contactos.Add(contacto);
        }
        else
        {
            contacto = App.Db.Contactos.First(c => c.Id == _existente.Id);
        }

        contacto.Nome = TxtNome.Text.Trim();
        contacto.EscolaId = SelEscola.SelectedItem?.Id;
        contacto.EntidadeExterna = string.IsNullOrWhiteSpace(TxtEntidadeExterna.Text) ? null : TxtEntidadeExterna.Text.Trim();
        contacto.Funcao = TxtFuncao.Text;
        contacto.Telefone = TxtTelefone.Text;
        contacto.Telemovel = TxtTelemovel.Text;
        contacto.Email = TxtEmail.Text;
        contacto.Observacoes = TxtObservacoes.Text;

        App.Db.SaveChanges();
        Sucesso = true;
        Close();
    }
}
