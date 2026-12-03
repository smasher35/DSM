using LeiriaDISIA.Services.RelatorioAnual;
using LeiriaDISIA.Services.RelatorioMensal;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using static LeiriaDISIA.Services.RelatorioAnual.RelatorioAnualPdf;

namespace LeiriaDISIA.Services.RelatorioPedidos;

/// <summary>
/// Guia de Visitas às Escolas (relatório do módulo Pedidos), para levar nas deslocações: roteiro com
/// mapa numerado e, para cada escola, morada e ligação ao mapa, contactos, infraestrutura, equipamento
/// a levar, última intervenção e os pedidos em forma de lista de verificação, com espaço para notas.
/// Visual moderno mas sóbrio e prático para imprimir (A4 retrato).
/// </summary>
public static class GuiaVisitasPdf
{
    private const double SedeLatitude = 39.741;
    private const double SedeLongitude = -8.8102;

    public static void Gerar(GuiaVisitasDados d, byte[] logoDisia, string caminhoDestino) =>
        Compor(d, logoDisia).GeneratePdf(caminhoDestino);

    public static Document Compor(GuiaVisitasDados d, byte[] logoDisia)
    {
        QuestPDF.Settings.License = LicenseType.Community;
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.MarginHorizontal(1.5f, Unit.Centimetre);
                page.MarginVertical(1.2f, Unit.Centimetre);
                page.DefaultTextStyle(x => x.FontFamily("Segoe UI").FontSize(9).FontColor(Texto).LineHeight(1.3f));
                page.Header().Element(h => Cabecalho(h, d, logoDisia));
                page.Footer().Element(f => Rodape(f, d));
                page.Content().Column(col =>
                {
                    Roteiro(col, d);
                    // As fichas seguem-se umas às outras (sem uma página por escola, para poupar papel);
                    // o cabeçalho de cada escola fica sempre junto do seu primeiro pedido.
                    col.Item().PageBreak();
                    for (var i = 0; i < d.Escolas.Count; i++)
                    {
                        if (i > 0) col.Item().PaddingVertical(14).Height(1.5f).Background(Contorno);
                        FichaEscola(col, d.Escolas[i]);
                    }
                });
            });
        });
    }

    private static void Cabecalho(IContainer container, GuiaVisitasDados d, byte[] logoDisia)
    {
        container.PaddingBottom(8).Column(col =>
        {
            col.Item().Row(row =>
            {
                row.RelativeItem().AlignBottom().Text(t =>
                {
                    t.Span("GUIA DE VISITAS ").FontSize(8).Bold().FontColor(Azul).LetterSpacing(0.08f);
                    t.Span("· PEDIDOS DE INTERVENÇÃO").FontSize(8).Bold().FontColor(Laranja).LetterSpacing(0.08f);
                });
                row.AutoItem().AlignBottom().PaddingRight(8).Text($"Emitido em {d.DataGeracao:dd/MM/yyyy HH:mm}").FontSize(7.5f).FontColor(TextoSuave);
                row.ConstantItem(22).Height(22).Image(logoDisia).FitArea();
            });
            col.Item().PaddingTop(4).Height(1.2f).Background(Contorno);
        });
    }

    private static void Rodape(IContainer container, GuiaVisitasDados d)
    {
        container.PaddingTop(6).Row(row =>
        {
            row.RelativeItem().Text("DISIA — Câmara Municipal de Leiria  ·  documento de trabalho para as deslocações às escolas")
                .FontSize(6.8f).FontColor(TextoSuave);
            row.AutoItem().Text(t =>
            {
                t.DefaultTextStyle(x => x.FontSize(7.5f).FontColor(TextoSuave));
                t.CurrentPageNumber().Bold().FontColor(Azul);
                t.Span(" / ");
                t.TotalPages();
            });
        });
    }

    // =========================================================================================
    // Página 1 — Roteiro
    // =========================================================================================

    private static void Roteiro(ColumnDescriptor col, GuiaVisitasDados d)
    {
        // Faixa de título com os números do roteiro
        col.Item().PaddingBottom(12).Layers(l =>
        {
            l.Layer().Svg(size => $"""
                <svg xmlns="http://www.w3.org/2000/svg" width="{GraficosSvg.F(size.Width)}" height="{GraficosSvg.F(size.Height)}">
                  <defs><linearGradient id="g" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#0B1F33" /><stop offset="1" stop-color="{Azul}" /></linearGradient></defs>
                  <rect x="0" y="0" width="{GraficosSvg.F(size.Width)}" height="{GraficosSvg.F(size.Height)}" rx="10" fill="url(#g)" />
                  <circle cx="{GraficosSvg.F(size.Width * 0.92)}" cy="0" r="{GraficosSvg.F(size.Height * 0.9)}" fill="#FFFFFF" fill-opacity="0.05" />
                  <rect x="0" y="{GraficosSvg.F(size.Height - 4)}" width="{GraficosSvg.F(size.Width)}" height="4" fill="{Laranja}" />
                </svg>
                """);
            l.PrimaryLayer().PaddingHorizontal(18).PaddingTop(16).PaddingBottom(18).Column(c =>
            {
                c.Item().Text("Guia de Visitas às Escolas").FontSize(22).Bold().FontColor(Colors.White);
                c.Item().Text($"Pedidos de intervenção  ·  {d.DataGeracao.ToString("dddd, d 'de' MMMM 'de' yyyy", Pt)}")
                    .FontSize(9.5f).FontColor("#9FD3F0");
                c.Item().PaddingTop(12).Row(r =>
                {
                    void Numero(string valor, string rotulo)
                    {
                        r.RelativeItem().Column(x =>
                        {
                            x.Item().Text(valor).FontSize(20).Bold().FontColor(Colors.White);
                            x.Item().Text(rotulo).FontSize(7.5f).FontColor("#C9DCEB");
                        });
                    }
                    Numero(N(d.Escolas.Count), d.Escolas.Count == 1 ? "escola a visitar" : "escolas a visitar");
                    Numero(N(d.TotalPedidos), d.TotalPedidos == 1 ? "pedido" : "pedidos");
                    Numero(d.MinutosEstimados > 0 ? Duracao(d.MinutosEstimados) : "—",
                        d.PedidosSemDuracao > 0 && d.MinutosEstimados > 0 ? $"tempo estimado ({N(d.PedidosSemDuracao)} sem estimativa)" : "tempo estimado");
                    Numero(N(d.ItensParaLevar), d.ItensParaLevar == 1 ? "equipamento a levar" : "equipamentos a levar");
                });
            });
        });

        // Mapa
        var comCoordenadas = d.Escolas.Where(e => e.Latitude is > 36 and < 43 && e.Longitude is > -10 and < -6).ToList();
        if (comCoordenadas.Count > 0)
        {
            var freguesias = MapaLeiriaDados.Freguesias.Select(f => new GraficosSvg.FreguesiaMapa(f.NomeCurto, f.LonLat, 0)).ToList();
            col.Item().Height(270).Layers(l =>
            {
                l.Layer().Svg(size => GraficosSvg.Cartao(size.Width, size.Height, "#FFFFFF", Contorno));
                l.PrimaryLayer().Padding(6).Svg(size => GraficosSvg.MapaVisitas(size.Width, size.Height, freguesias,
                    comCoordenadas.Select(e => (e.Longitude!.Value, e.Latitude!.Value, e.Numero.ToString())).ToList(),
                    (SedeLongitude, SedeLatitude), Azul, Laranja));
            });
            var semCoordenadas = d.Escolas.Count - comCoordenadas.Count;
            col.Item().PaddingTop(3).PaddingBottom(10).AlignCenter()
                .Text("Escolas a visitar, numeradas como na lista abaixo; o losango laranja é a sede do Município." +
                      (semCoordenadas > 0 ? $" {N(semCoordenadas)} sem localização registada." : ""))
                .FontSize(7.2f).Italic().FontColor(TextoSuave);
        }

        // Tabela do roteiro (cada linha liga à ficha da escola)
        col.Item().Table(t =>
        {
            t.ColumnsDefinition(c =>
            {
                c.ConstantColumn(30);
                c.RelativeColumn(3.6f);
                c.RelativeColumn(0.9f);
                c.RelativeColumn(0.8f);
                c.RelativeColumn(0.9f);
                c.RelativeColumn(0.9f);
                c.RelativeColumn(0.8f);
            });
            t.Header(h =>
            {
                foreach (var (cab, centro) in new[] { ("#", true), ("Escola", false), ("Agrup.", true), ("Pedidos", true), ("Tempo est.", true), ("Dist. sede", true), ("Levar", true) })
                {
                    var cel = h.Cell().Element(CelulaCabecalho);
                    (centro ? cel.AlignCenter() : cel).Text(cab).FontSize(7.2f).Bold().FontColor(Colors.White);
                }
            });
            for (var i = 0; i < d.Escolas.Count; i++)
            {
                var e = d.Escolas[i];
                var n = i;
                var minutos = e.Pedidos.Sum(p => p.DuracaoMinutos ?? 0);
                IContainer Cel(IContainer c) => CelulaDados(c, n).SectionLink(Seccao(e));
                t.Cell().Element(Cel).AlignCenter().Element(c => Circulo(c, e.Numero.ToString(), Azul, 15, 7.5f));
                t.Cell().Element(Cel).Column(c =>
                {
                    c.Item().Text(e.Nome).FontSize(8).Bold().FontColor(Navy);
                    var local = string.Join(" · ", new[] { e.CodigoPostalLocalidade, e.Telefone }.Where(s => s.Length > 0));
                    if (local.Length > 0) c.Item().Text(local).FontSize(6.8f).FontColor(TextoSuave);
                });
                t.Cell().Element(Cel).AlignCenter().Text(e.Agrupamento).FontSize(7.5f).Bold().FontColor(Azul);
                t.Cell().Element(Cel).AlignCenter().Text(N(e.Pedidos.Count)).FontSize(8.5f).Bold();
                t.Cell().Element(Cel).AlignCenter().Text(minutos > 0 ? Duracao(minutos) : "—").FontSize(7.8f);
                t.Cell().Element(Cel).AlignCenter().Text(e.DistanciaKm != null ? $"{N(e.DistanciaKm.Value, 1)} km" : "—").FontSize(7.8f);
                t.Cell().Element(Cel).AlignCenter().Text(e.ParaLevar.Count > 0 ? N(e.ParaLevar.Count) : "—").FontSize(8).Bold()
                    .FontColor(e.ParaLevar.Count > 0 ? Laranja : TextoSuave);
            }
        });
        col.Item().PaddingTop(3).Text("Clique numa escola para ir diretamente para a respetiva ficha. Distância: por estrada, a partir da sede.")
            .FontSize(7).Italic().FontColor(TextoSuave);
    }

    // =========================================================================================
    // Ficha de cada escola
    // =========================================================================================

    private static string Seccao(EscolaVisita e) => $"guia-escola-{e.Numero}";

    private static void FichaEscola(ColumnDescriptor col, EscolaVisita e)
    {
        col.Item().Section(Seccao(e)).ShowEntire().Column(bloco =>
        {
            // Cabeçalho da escola
            bloco.Item().Background(Navy).PaddingVertical(9).PaddingHorizontal(12).Row(r =>
            {
                r.ConstantItem(30).AlignMiddle().Element(c => Circulo(c, e.Numero.ToString(), Laranja, 26, 12));
                r.RelativeItem().PaddingLeft(10).AlignMiddle().Column(c =>
                {
                    c.Item().Text(e.Nome).FontSize(14).Bold().FontColor(Colors.White);
                    var sub = string.Join("  ·  ", new[] { e.AgrupamentoNome.Length > 0 ? $"Agrupamento {e.AgrupamentoNome}" : "", e.Tipo }.Where(s => s.Length > 0));
                    if (sub.Length > 0) c.Item().Text(sub).FontSize(8).FontColor("#9FD3F0");
                });
                r.AutoItem().AlignMiddle().Column(c =>
                {
                    c.Item().AlignRight().Text(Plural(e.Pedidos.Count, "pedido", "pedidos")).FontSize(11).Bold().FontColor(Colors.White);
                    var minutos = e.Pedidos.Sum(p => p.DuracaoMinutos ?? 0);
                    if (minutos > 0) c.Item().AlignRight().Text($"≈ {Duracao(minutos)}").FontSize(8).FontColor("#9FD3F0");
                });
            });

            // Informação da escola
            bloco.Item().Background(Fundo).BorderBottom(1).BorderColor(Contorno).Padding(10).Row(r =>
            {
                r.RelativeItem().Column(c =>
                {
                    // Algumas moradas já incluem o código postal: nesse caso não se repete.
                    var moradaTemCodigoPostal = System.Text.RegularExpressions.Regex.IsMatch(e.Morada, @"\d{4}-\d{3}");
                    Campo(c, "Morada", moradaTemCodigoPostal ? e.Morada
                        : string.Join(", ", new[] { e.Morada, e.CodigoPostalLocalidade }.Where(s => s.Length > 0)));
                    if (e.Freguesia.Length > 0) Campo(c, "Freguesia", e.Freguesia);
                    if (e.Telefone.Length > 0) Campo(c, "Telefone", e.Telefone);
                    if (e.Email.Length > 0) Campo(c, "Email", e.Email);
                    if (e.DistanciaKm != null) Campo(c, "Distância à sede", $"{N(e.DistanciaKm.Value, 1)} km (cerca de {N(2 * e.DistanciaKm.Value, 0)} km ida e volta)");
                    if (e.Latitude != null && e.Longitude != null)
                    {
                        var url = $"https://www.google.com/maps/dir/?api=1&destination={GraficosSvg.F(e.Latitude.Value)},{GraficosSvg.F(e.Longitude.Value)}";
                        c.Item().PaddingTop(3).Hyperlink(url).Text("Abrir o percurso no Google Maps").FontSize(8).Bold().FontColor(AzulMedio).Underline();
                    }
                });
                r.ConstantItem(14);
                r.RelativeItem().Column(c =>
                {
                    if (e.Infraestrutura.Length > 0) Campo(c, "Infraestrutura", e.Infraestrutura);
                    if (e.Parque.Count > 0)
                        Campo(c, "Equipamento registado", string.Join("  ·  ", e.Parque.Take(6).Select(p => $"{N(p.Valor)} {p.Nome}")) +
                                                          (e.Parque.Count > 6 ? "  ·  …" : ""));
                    if (e.UltimaIntervencao != null)
                        Campo(c, "Última intervenção", $"{e.UltimaIntervencao:dd/MM/yyyy}" + (e.UltimaIntervencaoResumo.Length > 0 ? $" — {e.UltimaIntervencaoResumo}" : ""));
                    if (e.ContactoAgrupamento.Length > 0) Campo(c, $"Agrupamento {e.Agrupamento}", e.ContactoAgrupamento);
                });
            });

            if (e.Contactos.Count > 0)
                bloco.Item().PaddingTop(6).Column(c =>
                {
                    c.Item().Text("CONTACTOS NA ESCOLA").FontSize(7).Bold().FontColor(Azul).LetterSpacing(0.06f);
                    foreach (var ct in e.Contactos)
                        c.Item().PaddingTop(2).Text(t =>
                        {
                            t.Span(ct.Nome).FontSize(8).Bold().FontColor(Navy);
                            if (ct.Funcao.Length > 0) t.Span($"  ({ct.Funcao})").FontSize(7.5f).FontColor(TextoSuave);
                            if (ct.Telefones.Length > 0) t.Span($"  ·  {ct.Telefones}").FontSize(8);
                            if (ct.Email.Length > 0) t.Span($"  ·  {ct.Email}").FontSize(7.5f).FontColor(TextoSuave);
                        });
                });

            if (e.ParaLevar.Count > 0)
                bloco.Item().PaddingTop(8).Layers(l =>
                {
                    l.Layer().Svg(size => GraficosSvg.Cartao(size.Width, size.Height, "#FFFBEB", "#FDE68A", Laranja, 5));
                    l.PrimaryLayer().PaddingLeft(14).PaddingRight(10).PaddingVertical(7).Column(c =>
                    {
                        c.Item().Text("LEVAR NESTA VISITA").FontSize(7.5f).Bold().FontColor("#B45309").LetterSpacing(0.06f);
                        foreach (var item in e.ParaLevar)
                            c.Item().PaddingTop(3).Row(rr =>
                            {
                                rr.ConstantItem(16).PaddingTop(1).Element(Caixa);
                                rr.RelativeItem().Text(t =>
                                {
                                    t.Span(item.Descricao).FontSize(8.3f).Bold().FontColor(Navy);
                                    t.Span($"  —  {item.Detalhe}").FontSize(7.8f).FontColor(TextoSuave);
                                });
                            });
                    });
                });

            if (e.EmReparacao.Count > 0)
                bloco.Item().PaddingTop(5).Text(t =>
                {
                    t.Span("Em reparação na DISIA: ").FontSize(7.8f).Bold().FontColor(TextoSuave);
                    t.Span(string.Join("; ", e.EmReparacao.Select(x => $"{x.Descricao} ({x.Detalhe})"))).FontSize(7.8f).FontColor(TextoSuave);
                });

            bloco.Item().PaddingTop(10).PaddingBottom(4).Row(r =>
            {
                r.ConstantItem(4).Height(12).Background(Turquesa);
                r.RelativeItem().PaddingLeft(6).Text("Pedidos a tratar").FontSize(11).Bold().FontColor(Navy);
            });
            if (e.Pedidos.Count > 0) CartaoPedido(bloco, e.Pedidos[0]);
        });

        foreach (var p in e.Pedidos.Skip(1)) CartaoPedido(col, p);

        // Notas gerais da visita
        col.Item().PaddingTop(8).ShowEntire().Column(c =>
        {
            c.Item().Text("NOTAS DA VISITA").FontSize(7.5f).Bold().FontColor(Azul).LetterSpacing(0.06f);
            c.Item().PaddingTop(4).Row(r =>
            {
                r.AutoItem().Text("Data: ____/____/______      Hora de chegada: ____:____      Hora de saída: ____:____").FontSize(8).FontColor(TextoSuave);
            });
            for (var i = 0; i < 3; i++) c.Item().PaddingTop(15).Height(0.6f).Background("#CBD5E1");
        });
    }

    private static void CartaoPedido(ColumnDescriptor col, PedidoVisita p)
    {
        col.Item().PaddingBottom(7).ShowEntire().Border(0.8f).BorderColor(Contorno).Row(r =>
        {
            r.ConstantItem(4).Background(p.CorEstado);
            r.ConstantItem(26).PaddingTop(10).AlignCenter().Element(Caixa);
            r.RelativeItem().PaddingVertical(7).PaddingRight(10).Column(c =>
            {
                c.Item().Text(t =>
                {
                    t.Span($"Pedido de {p.DataPedido:dd/MM/yyyy}").FontSize(8.8f).Bold().FontColor(Navy);
                    t.Span(p.EmAberto ? $"   há {Plural(p.DiasEmAberto, "dia", "dias")}" : "").FontSize(8)
                        .FontColor(p.DiasEmAberto > 21 ? Vermelho : p.DiasEmAberto > 7 ? Laranja : TextoSuave);
                    if (p.NumeroSiga.Length > 0) t.Span($"   ·   SIGA {p.NumeroSiga}").FontSize(8).FontColor(TextoSuave);
                    t.Span($"   ·   {p.Estado}").FontSize(8).Bold().FontColor(p.CorEstado);
                    if (p.DuracaoMinutos != null) t.Span($"   ·   ≈ {Duracao(p.DuracaoMinutos.Value)}").FontSize(8).FontColor(TextoSuave);
                    if (p.ObrigatorioNaRota) t.Span("   ·   OBRIGATÓRIO NA ROTA").FontSize(7.5f).Bold().FontColor(Vermelho);
                    if (p.Prioridade.Length > 0 && p.Prioridade != "Normal") t.Span($"   ·   Prioridade {p.Prioridade.ToLower(Pt)}").FontSize(7.5f).Bold().FontColor(Vermelho);
                });
                var quem = string.Join("  ·  ", new[] { p.Solicitante, p.ContactoSolicitante }.Where(s => s.Length > 0));
                if (quem.Length > 0)
                    c.Item().PaddingTop(1).Text($"Pedido por: {quem}").FontSize(7.8f).FontColor(TextoSuave);
                foreach (var linha in p.Razao.Replace("\r\n", "\n").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    c.Item().PaddingTop(3).Text(linha).FontSize(9).FontColor(Texto).LineHeight(1.35f);
                if (p.Motivo.Length > 0)
                    c.Item().PaddingTop(3).Text($"Em espera: {p.Motivo}").FontSize(8).Italic().FontColor("#B45309");
                if (p.Observacoes.Length > 0)
                    c.Item().PaddingTop(2).Text($"Observações: {p.Observacoes}").FontSize(8).FontColor(TextoSuave);
                c.Item().PaddingTop(6).Row(rr =>
                {
                    rr.AutoItem().Text("Feito:").FontSize(7.5f).FontColor(TextoSuave);
                    rr.RelativeItem().PaddingLeft(4).PaddingTop(9).Height(0.6f).Background("#CBD5E1");
                });
                c.Item().PaddingTop(12).Height(0.6f).Background("#CBD5E1");
            });
        });
    }

    // =========================================================================================
    // Utilitários
    // =========================================================================================

    private static void Campo(ColumnDescriptor c, string rotulo, string valor)
    {
        if (string.IsNullOrWhiteSpace(valor)) return;
        c.Item().PaddingBottom(3).Text(t =>
        {
            t.Span($"{rotulo}: ").FontSize(7.6f).Bold().FontColor(TextoSuave);
            t.Span(valor).FontSize(8.2f).FontColor(Navy);
        });
    }

    private static IContainer Caixa(IContainer c) =>
        c.Width(11).Height(11).Border(1.2f).BorderColor(Navy).Background(Colors.White);

    private static void Circulo(IContainer c, string texto, string cor, float tamanho, float fonte = 8)
    {
        c.Width(tamanho).Height(tamanho).Layers(l =>
        {
            l.PrimaryLayer().Svg(size => $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{GraficosSvg.F(size.Width)}\" height=\"{GraficosSvg.F(size.Height)}\"><circle cx=\"{GraficosSvg.F(size.Width / 2)}\" cy=\"{GraficosSvg.F(size.Height / 2)}\" r=\"{GraficosSvg.F(size.Width / 2 - 0.5)}\" fill=\"{cor}\" /></svg>");
            l.Layer().AlignCenter().AlignMiddle().Text(texto).FontSize(fonte).Bold().FontColor(Colors.White);
        });
    }

    private static string Duracao(int minutos) =>
        minutos < 60 ? $"{minutos} min" : minutos % 60 == 0 ? $"{minutos / 60} h" : $"{minutos / 60} h {minutos % 60:00}";
}
