using LeiriaDISIA.Services;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using LeiriaDISIA.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Win32;
// A grelha de escolas nesta janela tem x:Name="Grid", o que "esconde" o tipo
// System.Windows.Controls.Grid dentro desta classe; usa-se este alias quando é preciso o tipo.
using WpfGrid = System.Windows.Controls.Grid;

namespace LeiriaDISIA.Views;

/// <summary>
/// v16.25 — Módulo Escolas com o novo layout: números no cabeçalho, indicadores à esquerda
/// (por agrupamento, por tipo, infraestrutura, destaques), lista ao centro e, à direita, o resumo
/// da escola selecionada (equipamento, intervenções do ano por mês, últimas intervenções,
/// pedidos em aberto e equipamento recolhido). Tudo é recalculado ao filtrar e ao voltar de
/// uma janela de edição.
/// </summary>
public partial class EscolasWindow : Window
{
    private static readonly CultureInfo Pt = new("pt-PT");
    private static readonly string[] Meses = { "J", "F", "M", "A", "M", "J", "J", "A", "S", "O", "N", "D" };
    private static readonly string[] PaletaAgrupamentos = { "azul", "turquesa", "roxo", "ambar", "verde", "rosa", "indigo", "laranja" };

    private List<Escola> _todas = new();

    /// <summary>Lista atualmente visível na grelha (agrupamento + pesquisa + filtro rápido) — usada
    /// também pelo "Relatório do Módulo", que reflete exatamente o que está a ser visto.</summary>
    private List<Escola> _visiveis = new();

    public EscolasWindow()
    {
        InitializeComponent();
        // Perfil Guest (Services/SessaoAtual.PodeEditar): acesso só de leitura a este módulo.
        LeiriaDISIA.Services.PermissoesService.AplicarSomenteLeituraSeGuest(BtnInserir);

        CarregarCombos();
        RecarregarGrid();
    }

    private void MenuPrincipal_Click(object sender, RoutedEventArgs e) => Close();

    private void CarregarCombos()
    {
        var agrupamentos = App.Db.Agrupamentos.OrderBy(a => a.Nome).ToList();
        var comFiltroTodos = new List<Agrupamento> { new() { Id = 0, Nome = "(Todos os agrupamentos)" } };
        comFiltroTodos.AddRange(agrupamentos);
        CmbFiltroAgrupamento.ItemsSource = comFiltroTodos;
        CmbFiltroAgrupamento.SelectedIndex = 0;
    }

    private void RecarregarGrid()
    {
        var selecionada = (Grid.SelectedItem as Escola)?.Id;
        _todas = App.Db.Escolas.Include(e => e.Agrupamento).Where(e => e.Estado != EstadosEscola.Desativada).OrderBy(e => e.Nome).ToList();
        AplicarFiltro(selecionada);
    }

    private void AplicarFiltro(int? manterSelecao = null)
    {
        if (Grid == null || CmbFiltroAgrupamento == null) return; // ainda a inicializar

        IEnumerable<Escola> resultado = _todas;

        if (CmbFiltroAgrupamento.SelectedItem is Agrupamento ag && ag.Id != 0)
            resultado = resultado.Where(e => e.AgrupamentoId == ag.Id);

        var termo = TxtPesquisa?.Text?.Trim();
        if (!string.IsNullOrWhiteSpace(termo))
        {
            resultado = resultado.Where(e =>
                (e.Nome?.Contains(termo, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (e.Localidade?.Contains(termo, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (e.Freguesia?.Contains(termo, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (e.NomeAlternativo?.Contains(termo, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (e.CodGEPE?.ToString().Contains(termo) ?? false));
        }

        if (FiltroSemFibra?.IsChecked == true) resultado = resultado.Where(e => !e.TemInternetFibra);
        else if (FiltroEmObras?.IsChecked == true) resultado = resultado.Where(e => e.Estado == EstadosEscola.EmObras);
        else if (FiltroSemCoordenadas?.IsChecked == true) resultado = resultado.Where(e => e.Latitude == null || e.Longitude == null);
        else if (FiltroJardins?.IsChecked == true) resultado = resultado.Where(e => e.EhJardimInfancia);

        Grid.ItemsSource = _visiveis = resultado.ToList();
        TxtRodapeLista.Text = _visiveis.Count == _todas.Count
            ? $"{_visiveis.Count} escolas e jardins de infância  ·  duplo clique para editar"
            : $"{_visiveis.Count} de {_todas.Count} escolas (filtro ativo)  ·  duplo clique para editar";

        AtualizarResumo(_visiveis);

        // Mantém a escola que estava selecionada; senão, seleciona a primeira da lista.
        var alvo = (manterSelecao != null ? _visiveis.FirstOrDefault(e => e.Id == manterSelecao) : null) ?? _visiveis.FirstOrDefault();
        Grid.SelectedItem = alvo;
        if (alvo == null) MostrarDetalhe(null);
    }

    /// <summary>Números do cabeçalho e indicadores da esquerda, sempre sobre a lista visível.</summary>
    private void AtualizarResumo(List<Escola> visiveis)
    {
        var total = visiveis.Count;
        KpiEscolas.Valor = total.ToString("N0", Pt);
        KpiEscolas.Progresso = _todas.Count == 0 ? 0 : total / (double)_todas.Count;
        KpiEscolas.Rotulo = total == _todas.Count ? "escolas e JI" : $"de {_todas.Count} escolas e JI";
        var alunos = visiveis.Sum(e => e.NumeroAlunos ?? 0);
        KpiAlunos.Valor = alunos > 0 ? alunos.ToString("N0", Pt) : "—";
        KpiAlunos.Rotulo = alunos > 0 ? "alunos" : "alunos (por preencher)";
        KpiAgrupamentos.Valor = visiveis.Where(e => e.AgrupamentoId != null).Select(e => e.AgrupamentoId).Distinct().Count().ToString(Pt);
        var obras = visiveis.Count(e => e.Estado == EstadosEscola.EmObras);
        KpiEmObras.Valor = obras.ToString(Pt);
        KpiEmObras.Progresso = total == 0 ? 0 : obras / (double)total;
        var semCoord = visiveis.Count(e => e.Latitude == null || e.Longitude == null);
        KpiPorGeocodificar.Valor = semCoord.ToString(Pt);
        KpiPorGeocodificar.Progresso = total == 0 ? 0 : semCoord / (double)total;

        // Por agrupamento (sigla, para caber)
        var porAgr = visiveis
            .GroupBy(e => e.Agrupamento?.Nome ?? "Sem agrupamento")
            .Select(g => (Nome: TitleCase(g.Key), Total: g.Count()))
            .OrderByDescending(g => g.Total)
            .ToList();
        BarrasAgrupamento.Definir(porAgr.Select((g, i) => (g.Nome, (double)g.Total, PaletaAgrupamentos[i % PaletaAgrupamentos.Length])));

        // Por tipo
        var porTipo = visiveis
            .GroupBy(e => string.IsNullOrWhiteSpace(e.Tipo) ? "Sem tipo" : e.Tipo!.Trim())
            .Select(g => (Nome: g.Key, Total: g.Count()))
            .OrderByDescending(g => g.Total)
            .ToList();
        BarrasTipo.Definir(porTipo.Select(g => (g.Nome, (double)g.Total,
            g.Nome.Contains("Jardim", StringComparison.OrdinalIgnoreCase) ? "turquesa" :
            g.Nome.Contains("Básica", StringComparison.OrdinalIgnoreCase) ? "azul" : "roxo")));

        // Infraestrutura
        string Pct(int n) => total == 0 ? "" : $" · {n * 100.0 / total:0}%";
        var fibra = visiveis.Count(e => e.TemInternetFibra);
        var cctv = visiveis.Count(e => e.TemCCTV);
        var vpn = visiveis.Count(e => e.TemVPN);
        var bib = visiveis.Count(e => e.TemBiblioteca);
        StatFibra.Valor = fibra.ToString(Pt); StatFibra.Rotulo = "fibra" + Pct(fibra);
        StatCCTV.Valor = cctv.ToString(Pt); StatCCTV.Rotulo = "CCTV" + Pct(cctv);
        StatVPN.Valor = vpn.ToString(Pt); StatVPN.Rotulo = "VPN" + Pct(vpn);
        StatBiblioteca.Valor = bib.ToString(Pt); StatBiblioteca.Rotulo = "biblioteca" + Pct(bib);

        AtualizarDestaques(visiveis);
    }

    private static string TitleCase(string s) =>
        s.Any(char.IsLower) ? s : Pt.TextInfo.ToTitleCase(s.ToLower(Pt));

    // ---------------------------------------------------------------- escola selecionada

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        MostrarDetalhe(Grid.SelectedItem as Escola);

    private void MostrarDetalhe(Escola? escola)
    {
        if (escola == null)
        {
            PainelDetalhe.Visibility = Visibility.Collapsed;
            TxtDetalheVazio.Visibility = Visibility.Visible;
            return;
        }
        PainelDetalhe.Visibility = Visibility.Visible;
        TxtDetalheVazio.Visibility = Visibility.Collapsed;

        TxtDetNome.Text = escola.Nome;
        var local = string.Join(" · ", new[] { escola.Freguesia, escola.Localidade }.Where(t => !string.IsNullOrWhiteSpace(t)).Distinct());
        if (escola.DistanciaKmSede is double km) local += $" · {km.ToString("0.0", Pt)} km da sede";
        TxtDetLocal.Text = string.IsNullOrWhiteSpace(local) ? "Localização por preencher" : local;
        TxtDetTelefone.Text = string.IsNullOrWhiteSpace(escola.Telefone) ? "sem telefone" : escola.Telefone;
        TxtDetEmail.Text = string.IsNullOrWhiteSpace(escola.Email) ? "sem email" : escola.Email;

        var ano = DateTime.Today.Year;
        var id = escola.Id;

        var equipamento = App.Db.Equipamentos.AsNoTracking().Where(q => q.EscolaId == id).Select(q => q.Tipo).ToList();
        DetEquip.Valor = equipamento.Count.ToString(Pt);
        BarrasDetEquip.Definir(equipamento
            .GroupBy(t => string.IsNullOrWhiteSpace(t) ? "Outro" : t!.Trim())
            .Select(g => (g.Key, (double)g.Count(), "roxo"))
            .OrderByDescending(g => g.Item2)
            .Take(6));

        var intervAno = App.Db.Intervencoes.AsNoTracking().Where(i => i.EscolaId == id && i.Ano == ano).Select(i => i.Mes).ToList();
        DetInterv.Valor = intervAno.Count.ToString(Pt);
        CartaoDetMeses.Header = $"Intervenções por mês · {ano}";
        ColunasDetMeses.Definir(Enumerable.Range(1, 12).Select(m => (Meses[m - 1], (double)intervAno.Count(x => x == m))),
            destaque: DateTime.Today.Month - 1);

        DetPedidos.Valor = App.Db.PedidosIntervencao.AsNoTracking().Count(p => p.EscolaId == id &&
            (p.Estado == EstadoPedido.Pendente || p.Estado == EstadoPedido.EmAndamento || p.Estado == EstadoPedido.EmEspera)).ToString(Pt);
        DetRecolhidos.Valor = App.Db.EquipamentosRecolhidos.AsNoTracking().Count(r => r.DataEntrega == null && r.Equipamento != null && r.Equipamento.EscolaId == id).ToString(Pt);

        ListaDetHistorico.Children.Clear();
        var ultimas = App.Db.Intervencoes.AsNoTracking().Where(i => i.EscolaId == id)
            .OrderByDescending(i => i.Data).Take(4).Select(i => new { i.Data, i.Descricao }).ToList();
        if (ultimas.Count == 0)
        {
            var vazio = new TextBlock { Text = "Ainda sem intervenções registadas.", FontSize = 12 };
            vazio.SetResourceReference(TextBlock.ForegroundProperty, "BrushTextSecondary");
            ListaDetHistorico.Children.Add(vazio);
        }
        foreach (var u in ultimas)
        {
            var linha = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var data = new TextBlock { Text = u.Data.ToString("dd MMM", Pt), Width = 52, FontSize = 12, FontWeight = FontWeights.Bold };
            data.SetResourceReference(TextBlock.ForegroundProperty, "BrushPrimaryText");
            DockPanel.SetDock(data, Dock.Left);
            var texto = (u.Descricao ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
            var desc = new TextBlock { Text = texto, FontSize = 12, TextWrapping = TextWrapping.Wrap, MaxHeight = 34, TextTrimming = TextTrimming.WordEllipsis, ToolTip = texto };
            desc.SetResourceReference(TextBlock.ForegroundProperty, "BrushTextPrimary");
            linha.Children.Add(data);
            linha.Children.Add(desc);
            ListaDetHistorico.Children.Add(linha);
        }
    }

    private void DetEditar_Click(object sender, RoutedEventArgs e) => EditarSelecionada();

    private void DetHistorico_Click(object sender, RoutedEventArgs e)
    {
        if (Grid.SelectedItem is not Escola escola) return;
        new HistoricoIntervencoesEscolaWindow(escola) { Owner = this }.ShowDialog();
        MostrarDetalhe(escola);
    }

    private void EditarSelecionada()
    {
        if (Grid.SelectedItem is not Escola escola) return;
        var janela = new EscolaEditWindow(escola) { Owner = this };
        janela.ShowDialog();
        if (janela.Sucesso) RecarregarGrid();
    }

    // ---------------------------------------------------------------- disposição

    /// <summary>Em ecrãs estreitos recolhe primeiro os indicadores da esquerda e depois o
    /// resumo da direita, para a lista nunca ficar espremida.</summary>
    private void ZonaCorpo_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var largura = e.NewSize.Width;
        var mostrarEsquerda = largura >= 1180;
        var mostrarDireita = largura >= 900;
        ColEsquerda.Width = mostrarEsquerda ? new GridLength(260) : new GridLength(0);
        ColEspaco1.Width = mostrarEsquerda ? new GridLength(12) : new GridLength(0);
        ZonaEsquerda.Visibility = mostrarEsquerda ? Visibility.Visible : Visibility.Collapsed;
        ColDireita.Width = mostrarDireita ? new GridLength(largura >= 1500 ? 380 : 330) : new GridLength(0);
        ColEspaco2.Width = mostrarDireita ? new GridLength(12) : new GridLength(0);
        ZonaDireita.Visibility = mostrarDireita ? Visibility.Visible : Visibility.Collapsed;
    }

    private void FiltroRapido_Checked(object sender, RoutedEventArgs e) => AplicarFiltro((Grid?.SelectedItem as Escola)?.Id);

    /// <summary>Destaques cruzados com outros módulos: escola com mais equipamento instalado, mais
    /// pedidos de intervenção em aberto e mais intervenções registadas (histórico completo, sem
    /// restrição de data — mesmo critério "sempre" já usado no destaque equivalente de
    /// Equipamentos). Cada painel só fica visível quando há pelo menos uma escola com valor > 0 a
    /// apresentar, para não mostrar uma frase vazia numa base de dados nova ou já toda filtrada.
    /// Os três totais são pré-calculados de uma só vez por tabela (GroupBy), em vez de uma consulta
    /// por escola, tal como em EquipamentosWindow.xaml.cs → AtualizarMaisIntervencionado.</summary>
    private void AtualizarDestaques(List<Escola> visiveis)
    {
        if (visiveis.Count == 0)
        {
            PainelEscolaMaisEquipamento.Visibility = Visibility.Collapsed;
            PainelEscolaMaisPedidos.Visibility = Visibility.Collapsed;
            PainelEscolaMaisIntervencoes.Visibility = Visibility.Collapsed;
            return;
        }

        var idsVisiveis = visiveis.Select(e => e.Id).ToHashSet();

        var porEquipamento = App.Db.Equipamentos
            .Where(eq => eq.EscolaId != null && idsVisiveis.Contains(eq.EscolaId.Value))
            .GroupBy(eq => eq.EscolaId!.Value)
            .Select(g => new { EscolaId = g.Key, Total = g.Count() })
            .OrderByDescending(x => x.Total)
            .FirstOrDefault();
        DefinirDestaque(PainelEscolaMaisEquipamento, TxtEscolaMaisEquipamento, visiveis, porEquipamento?.EscolaId, porEquipamento?.Total, "equipamento(s)");

        var porPedidosAbertos = App.Db.PedidosIntervencao
            .Where(p => idsVisiveis.Contains(p.EscolaId) &&
                        (p.Estado == EstadoPedido.Pendente || p.Estado == EstadoPedido.EmAndamento || p.Estado == EstadoPedido.EmEspera))
            .GroupBy(p => p.EscolaId)
            .Select(g => new { EscolaId = g.Key, Total = g.Count() })
            .OrderByDescending(x => x.Total)
            .FirstOrDefault();
        DefinirDestaque(PainelEscolaMaisPedidos, TxtEscolaMaisPedidos, visiveis, porPedidosAbertos?.EscolaId, porPedidosAbertos?.Total, "pedido(s) em aberto");

        var porIntervencoes = App.Db.Intervencoes
            .Where(i => idsVisiveis.Contains(i.EscolaId))
            .GroupBy(i => i.EscolaId)
            .Select(g => new { EscolaId = g.Key, Total = g.Count() })
            .OrderByDescending(x => x.Total)
            .FirstOrDefault();
        DefinirDestaque(PainelEscolaMaisIntervencoes, TxtEscolaMaisIntervencoes, visiveis, porIntervencoes?.EscolaId, porIntervencoes?.Total, "intervenção(ões)");
    }

    /// <summary>Aplica o resultado de uma das três consultas de <see cref="AtualizarDestaques"/> ao
    /// painel/texto correspondente — esconde o painel quando não há nenhuma escola com valor > 0
    /// (ex.: nenhum pedido em aberto entre as escolas visíveis). Recebe um <see cref="Run"/>, não um
    /// <see cref="TextBlock"/> — no XAML (ver Views/EscolasWindow.xaml) cada texto de destaque é um
    /// "&lt;Run x:Name=...&gt;" dentro de um TextBlock com TextWrapping="Wrap" (mesmo padrão já usado
    /// nos painéis "Mais Intervencionado" de Equipamentos), precisamente para poder quebrar linha; um
    /// Run tem a sua própria propriedade Text, mas não é um TextBlock.</summary>
    private static void DefinirDestaque(Border painel, Run txt, List<Escola> visiveis, int? escolaId, int? total, string unidade)
    {
        if (escolaId == null || total is null or 0)
        {
            painel.Visibility = Visibility.Collapsed;
            return;
        }

        var escola = visiveis.First(e => e.Id == escolaId.Value);
        txt.Text = $"{escola.Nome} — {total} {unidade}";
        painel.Visibility = Visibility.Visible;
    }

    private void Filtro_Changed(object sender, SelectionChangedEventArgs e) => AplicarFiltro((Grid?.SelectedItem as Escola)?.Id);
    private void Filtro_TextChanged(object sender, TextChangedEventArgs e) => AplicarFiltro((Grid?.SelectedItem as Escola)?.Id);

    private void Inserir_Click(object sender, RoutedEventArgs e)
    {
        var janela = new EscolaEditWindow(null) { Owner = this };
        janela.ShowDialog();
        if (janela.Sucesso) RecarregarGrid();
    }

    private void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e) => EditarSelecionada();

    private void Relatorio_Click(object sender, RoutedEventArgs e)
    {
        // (1.1/4.1) O relatório deve refletir apenas o que está a ser visualizado: mantém o título
        // e o nome de ficheiro a refletirem o agrupamento selecionado (quando aplicável), mas passa
        // também a lista completa de IDs atualmente visíveis, para a pesquisa por texto (que antes
        // era ignorada aqui) ser igualmente respeitada, e para poder bloquear a geração se o filtro
        // não corresponder a nenhuma escola.
        if (_visiveis.Count == 0)
        {
            MessageBox.Show("Não existem escolas a corresponder ao filtro atual para incluir no relatório.",
                "Sem dados para o relatório", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var agrupamentoSelecionado = CmbFiltroAgrupamento?.SelectedItem as Agrupamento;
        var filtrado = agrupamentoSelecionado is not null && agrupamentoSelecionado.Id != 0;

        var nomeFicheiroBase = filtrado
            ? $"Lista_Escolas_{LimparNomeFicheiro(agrupamentoSelecionado!.Nome)}"
            : "Lista_Total_Escolas";

        var dialog = new SaveFileDialog
        {
            Title = filtrado ? "Guardar lista de escolas do agrupamento" : "Guardar lista total de escolas",
            Filter = "Ficheiro PDF (*.pdf)|*.pdf",
            FileName = $"{nomeFicheiroBase}_{DateTime.Today:yyyyMMdd}.pdf"
        };
        if (dialog.ShowDialog() != true) return;

        try
        {
            var servico = new LeiriaDISIA.Services.RelatorioService(App.Db);
            servico.GerarListaTotalEscolas(dialog.FileName, filtrado ? agrupamentoSelecionado!.Id : null,
                _visiveis.Select(esc => esc.Id).ToList());

            var abrir = MessageBox.Show("Relatório PDF gerado com sucesso. Deseja abri-lo agora?",
                "Concluído", MessageBoxButton.YesNo, MessageBoxImage.Information);
            if (abrir == MessageBoxResult.Yes)
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dialog.FileName) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Erro ao gerar o relatório:\n{ex.Message}", "Erro", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static string LimparNomeFicheiro(string? nome)
    {
        if (string.IsNullOrWhiteSpace(nome)) return "Agrupamento";
        var invalidos = Path.GetInvalidFileNameChars();
        var limpo = new string(nome.Where(c => !invalidos.Contains(c)).ToArray());
        return limpo.Replace(" ", "_");
    }
}
