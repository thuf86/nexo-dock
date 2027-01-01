using System.IO.Compression;
using System.Security.Cryptography;
using NexoDock.Core;
using NexoDock.Core.Models;
using NexoDock.Core.Services;

namespace NexoDock.Core.Tests;

public class IconOpticsTests
{
    private static byte[] Block(int n, int x, int y, int w, int h, byte alpha = 255)
    {
        var p = new byte[n * n * 4];
        for (int j = y; j < y + h; j++) for (int i = x; i < x + w; i++) for (int c = 0; c < 4; c++) p[(j * n + i) * 4 + c] = alpha;
        return p;
    }

    [Fact]
    public void Borda_suavizada_sem_pre_multiplicacao_e_corrigida_uma_unica_vez()
    {
        byte[] p = [255, 200, 100, 51, 10, 20, 30, 255];
        IconOptics.Premultiply(p);
        Assert.Equal(new byte[] { 51, 40, 20, 51, 10, 20, 30, 255 }, p);
        IconOptics.Premultiply(p);
        Assert.Equal(new byte[] { 51, 40, 20, 51, 10, 20, 30, 255 }, p);
        byte[] arredondado = [52, 40, 20, 51]; IconOptics.Premultiply(arredondado);
        Assert.Equal(new byte[] { 52, 40, 20, 51 }, arredondado);
    }

    [Fact]
    public void Icone_pequeno_em_quadro_vazio_passa_a_ocupar_o_quadro()
    {
        var (n, p) = IconOptics.Balance(256, 256, Block(256, 0, 0, 48, 48));
        Assert.InRange(n, 49, 54);
        Assert.Equal(0, p[3]); Assert.Equal(255, p[(n / 2 * n + n / 2) * 4 + 3]);
    }

    [Fact]
    public void Quadrado_cheio_fica_menor_que_forma_alongada_e_imagem_vazia_nao_falha()
    {
        int quadrado = IconOptics.Balance(100, 100, Block(100, 0, 0, 100, 100)).Size, largo = IconOptics.Balance(100, 100, Block(100, 0, 20, 100, 60)).Size;
        Assert.InRange(quadrado, 110, 112); Assert.Equal(100, largo);
        Assert.Equal(100, IconOptics.Balance(100, 100, new byte[40000]).Size);
    }

    [Fact]
    public void Reducao_usa_a_media_e_respeita_a_resolucao_pedida()
    {
        var (w, h, p) = IconOptics.Reduce(256, 256, Block(256, 0, 0, 1, 2), 128);
        Assert.Equal((128, 128), (w, h)); Assert.Equal(128, p[3]);
        Assert.Equal(48, IconOptics.Reduce(48, 48, Block(48, 0, 0, 48, 48), 128).W);
        Assert.Equal(128, IconOptics.SourceSize(72)); Assert.Equal(256, IconOptics.SourceSize(144));
    }
}

public class RestorePreferencesTests
{
    [Fact]
    public void Volta_ao_padrao_sem_apagar_o_que_a_pessoa_montou()
    {
        var s = DefaultSettings.Create(); var p = s.ActiveProfile; p.Name = "Meu"; s.FirstRunDone = true;
        s.Profiles.Add(DefaultSettings.CreateProfile("Outro", "code")); s.Profiles[1].Main.Layout.IconSize = 90;
        p.Main.Items.Add(new() { Kind = DockItemKind.Group, Name = "Redes", Children = [new() { Kind = DockItemKind.Url, Name = "Site", Target = "https://exemplo.com" }] });
        var t = ThemeCatalog.Clone(ThemeCatalog.BuiltIn[0], "meu", "Meu tema"); s.CustomThemes.Add(t); p.ThemeId = "meu";
        p.Main.Layout.Side = DockSide.Left; p.Main.Layout.IconSize = 100; p.Behavior.Mode = VisibilityMode.AlwaysVisible; p.SeparatePinned = true; p.Frame = DockFrame.IconsOnly;
        s.Animation.Speed = 2; s.Animation.LaunchEffect = LaunchEffect.None; s.Hotkeys.ToggleDock = "Ctrl+Alt+Q"; s.General.ShowLabels = false; s.General.ReplaceTaskbar = true; s.General.TrackRecents = false; s.Launcher.Favorites.Add("app");

        var r = DefaultSettings.RestorePreferences(s); var q = r.ActiveProfile; var l = new LayoutSettings();
        Assert.All(r.Profiles, x => { Assert.Equal("nexo-dark", x.ThemeId); Assert.Equal(l.IconSize, x.Main.Layout.IconSize); });
        Assert.Equal(DockSide.Bottom, q.Main.Layout.Side); Assert.Equal(VisibilityMode.FullscreenHide, q.Behavior.Mode); Assert.False(q.SeparatePinned); Assert.Equal(DockFrame.Full, q.Frame);
        Assert.Equal(1, r.Animation.Speed); Assert.Equal(LaunchEffect.Bounce, r.Animation.LaunchEffect); Assert.Equal(new HotkeySettings().ToggleDock, r.Hotkeys.ToggleDock); Assert.True(r.General.ShowLabels);

        Assert.Equal(["Meu", "Outro"], r.Profiles.Select(x => x.Name)); Assert.Equal(p.Main.Items.Select(i => i.Id), q.Main.Items.Select(i => i.Id)); Assert.Equal("Site", q.Main.Items.Last().Children[0].Name);
        Assert.Single(r.CustomThemes); Assert.True(r.General.ReplaceTaskbar); Assert.False(r.General.TrackRecents); Assert.True(r.FirstRunDone); Assert.Equal(["app"], r.Launcher.Favorites);
        Assert.Equal(100, p.Main.Layout.IconSize); // o original não muda
    }
}

public class IndicatorTests
{
    [Fact]
    public void Temas_de_fabrica_destacam_o_icone_aberto() => Assert.All(ThemeCatalog.BuiltIn, t => Assert.Equal(IndicatorStyle.Highlight, t.Indicator));

    [Theory]
    [InlineData(3, IndicatorStyle.Dots, IndicatorStyle.Highlight)]
    [InlineData(3, IndicatorStyle.Pill, IndicatorStyle.Highlight)]
    [InlineData(3, IndicatorStyle.Line, IndicatorStyle.Line)]
    [InlineData(3, IndicatorStyle.None, IndicatorStyle.None)]
    [InlineData(4, IndicatorStyle.Dots, IndicatorStyle.Dots)]
    public void Pontos_de_temas_antigos_viram_destaque_e_a_escolha_nova_e_mantida(int schema, IndicatorStyle antes, IndicatorStyle depois)
    {
        var s = DefaultSettings.Create(); var t = ThemeCatalog.Clone(ThemeCatalog.BuiltIn[0], "meu", "Meu"); t.Indicator = antes; t.Accent = "#123456";
        s.CustomThemes.Add(t); s.ActiveProfile.ThemeId = "meu"; s.Schema = schema;
        var r = SettingsStore.Deserialize(SettingsStore.Serialize(s));
        Assert.Equal(depois, r.CustomThemes[0].Indicator); Assert.Equal("#123456", r.CustomThemes[0].Accent); Assert.Equal("meu", r.ActiveProfile.ThemeId);
    }
}

public sealed class TempDir : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("nexo").FullName;
    public string File(string n) => System.IO.Path.Combine(Path, n);
    public void Dispose() => Directory.Delete(Path, true);
}

public class SettingsTests
{
    [Fact]
    public void Salva_e_le_todas_as_secoes()
    {
        using var t = new TempDir();
        var store = new SettingsStore(t.File("c.json"), t.File("bk"));
        var s = DefaultSettings.Create();
        s.General.ReplaceTaskbar = true;
        s.ActiveProfile.Main.Layout.Side = DockSide.Left;
        s.ActiveProfile.Main.Items.Add(new() { Kind = DockItemKind.Group, Name = "Redes", Children = [new() { Kind = DockItemKind.Network, Target = @"\\srv\x", Name = "Ação" }] });
        store.Save(s);
        var (r, o) = store.Load();
        Assert.Equal(LoadOutcome.Loaded, o);
        Assert.True(r.General.ReplaceTaskbar);
        Assert.Equal(DockSide.Left, r.ActiveProfile.Main.Layout.Side);
        Assert.Equal("Ação", r.ActiveProfile.Main.Items.Last().Children[0].Name);
    }

    [Fact]
    public void Arquivo_corrompido_recupera_copia_anterior_e_preserva_original()
    {
        using var t = new TempDir();
        var store = new SettingsStore(t.File("c.json"), t.File("bk"));
        var s = DefaultSettings.Create();
        s.ActiveProfile.Name = "Bom"; store.Save(s); store.Save(s);
        File.WriteAllText(t.File("c.json"), "{ \"Schema\": 1, \"Prof");
        var (r, o) = store.Load();
        Assert.Equal(LoadOutcome.RecoveredFromBackup, o);
        Assert.Equal("Bom", r.ActiveProfile.Name);
        Assert.True(File.Exists(t.File("c.json.corrompido")));
    }

    [Fact]
    public void Sem_copia_valida_usa_backup_e_depois_padrao()
    {
        using var t = new TempDir();
        var store = new SettingsStore(t.File("c.json"), t.File("bk"));
        File.WriteAllText(t.File("c.json"), "lixo");
        Assert.Equal(LoadOutcome.ResetAfterCorruption, store.Load().Outcome);
        var s = DefaultSettings.Create(); s.ActiveProfile.Name = "B"; store.CreateBackup(s);
        Assert.Equal("B", store.Load().Settings.ActiveProfile.Name);
    }

    [Fact]
    public void Normaliza_arquivo_editado_a_mao()
    {
        var s = SettingsStore.Deserialize("""{"ActiveProfileId":"x","Profiles":[{"Id":"a","ThemeId":"nao-existe","Docks":[{"Layout":{"IconSize":9999,"Magnification":-3},"Items":[null,{"Id":"i","Kind":"Group","Children":[{"Id":"i","Kind":"Group"},{"Id":"i","Kind":"App"}]}]}]},{"Id":"a"}]}""");
        Assert.Equal("a", s.ActiveProfileId);
        Assert.Equal("nexo-dark", s.Profiles[0].ThemeId);
        Assert.Equal(128, s.Profiles[0].Main.Layout.IconSize);
        Assert.Equal(1, s.Profiles[0].Main.Layout.Magnification);
        var g = Assert.Single(s.Profiles[0].Main.Items);
        Assert.Equal(DockItemKind.App, Assert.Single(g.Children).Kind);
        Assert.NotEqual(g.Id, g.Children[0].Id);
        Assert.NotEqual("a", s.Profiles[1].Id);
        Assert.NotEmpty(s.Profiles[1].Docks);
    }

    [Fact]
    public void Versao_mais_nova_e_recusada() =>
        Assert.Throws<InvalidDataException>(() => SettingsStore.Deserialize("""{"Schema":99}"""));

    [Fact]
    public void Backup_restaura_icones_e_ignora_caminhos_maliciosos()
    {
        using var t = new TempDir();
        Directory.CreateDirectory(t.File("ic")); File.WriteAllText(t.File("ic/a.png"), "x");
        var store = new SettingsStore(t.File("c.json"), t.File("bk"));
        var b = store.CreateBackup(DefaultSettings.Create(), t.File("ic"));
        using (var z = ZipFile.Open(b, ZipArchiveMode.Update))
        {
            using (var w = new StreamWriter(z.CreateEntry("icones/../../fora.txt").Open())) w.Write("mal");
            using (var w = new StreamWriter(z.CreateEntry("icones/..\\fora2.txt").Open())) w.Write("mal");
        }
        SettingsStore.ReadBackup(b, t.File("out/ic"));
        Assert.True(File.Exists(t.File("out/ic/a.png")));
        Assert.False(File.Exists(t.File("fora.txt")));
        Assert.False(File.Exists(t.File("fora2.txt")));
        Assert.DoesNotContain(Directory.GetFiles(t.File("out"), "*", SearchOption.AllDirectories), f => f.Contains("fora2"));
    }

    [Fact]
    public void Backup_automatico_e_diario_e_limitado()
    {
        using var t = new TempDir();
        var store = new SettingsStore(t.File("c.json"), t.File("bk"));
        Directory.CreateDirectory(t.File("bk"));
        for (int i = 1; i <= 12; i++) { var f = t.File($"bk/auto-{i:00}.nexobackup"); File.WriteAllText(f, ""); File.SetLastWriteTime(f, DateTime.Now.AddDays(-i)); }
        store.DailyBackup(DefaultSettings.Create(), null);
        store.DailyBackup(DefaultSettings.Create(), null);
        Assert.Equal(7, store.ListBackups().Count);
    }

    [Fact]
    public void Clonar_perfil_gera_ids_novos()
    {
        var p = DefaultSettings.CreateProfile("A", "code");
        var c = SettingsNormalizer.Clone(p, "B");
        Assert.Equal(p.Main.Items.Count, c.Main.Items.Count);
        Assert.Empty(p.Main.Items.Select(i => i.Id).Intersect(c.Main.Items.Select(i => i.Id)));
    }
}

public class ObserverTests
{
    [Fact]
    public void Observa_propriedades_aninhadas_e_itens_novos()
    {
        var s = DefaultSettings.Create(); int n = 0;
        using var o = new GraphObserver(s); o.Changed += (_, _) => n++;
        s.ActiveProfile.Main.Layout.IconSize = 60; Assert.Equal(1, n);
        s.ActiveProfile.Main.Layout.IconSize = 60; Assert.Equal(1, n);
        var i = new DockItem(); s.ActiveProfile.Main.Items.Add(i); Assert.Equal(2, n);
        i.Name = "x"; Assert.Equal(3, n);
        s.ActiveProfile.Main.Layout = new(); Assert.Equal(4, n);
        s.ActiveProfile.Main.Layout.Spacing = 1; Assert.Equal(5, n);
        o.Dispose(); i.Name = "y"; Assert.Equal(5, n);
    }
}

public class LayoutTests
{
    private static Slot[] Icons(int n, double s = 48) => Enumerable.Repeat(new Slot(s, true), n).ToArray();

    [Fact]
    public void Em_repouso_nao_ha_ampliacao()
    {
        var r = new LayoutResult();
        DockLayoutEngine.Compute(Icons(5), 8, 100, 0, 1.6, 120, -1000, 1000, r);
        Assert.Equal(5 * 48 + 4 * 8, r.BaseLength); Assert.Equal(0, r.Start);
        Assert.All(r.Scale.Take(5), x => Assert.Equal(1, x));
    }

    [Theory] [InlineData(0)] [InlineData(24)] [InlineData(51)] [InlineData(133.3)] [InlineData(270)]
    public void Ponto_sob_o_ponteiro_fica_fixo_e_icones_nao_se_sobrepoem(double cursor)
    {
        var r = new LayoutResult(); var s = Icons(5);
        DockLayoutEngine.Compute(s, 8, cursor, 1, 2, 130, -1000, 2000, r);
        for (int i = 0; i < 5; i++)
        {
            double a = i * 56, len = 48, left = r.Center[i] - len * r.Scale[i] / 2;
            if (cursor >= a && cursor <= a + len) Assert.Equal(cursor, left + (cursor - a) * r.Scale[i], 6);
            if (i > 0) Assert.Equal(8, left - (r.Center[i - 1] + 24 * r.Scale[i - 1]), 6);
        }
    }

    [Fact]
    public void Movimento_do_ponteiro_e_continuo()
    {
        var r = new LayoutResult(); double? prev = null;
        for (double c = 0; c <= 272; c += 0.25)
        {
            DockLayoutEngine.Compute(Icons(5), 8, c, 1, 2, 130, -1000, 2000, r);
            if (prev is { } p) Assert.True(Math.Abs(r.Center[2] - p) < 1.5, $"salto em {c}");
            prev = r.Center[2];
        }
    }

    [Fact]
    public void Faixa_ampliada_respeita_limites_do_monitor()
    {
        var r = new LayoutResult();
        DockLayoutEngine.Compute(Icons(5), 8, 10, 1, 2, 130, -5, 900, r);
        Assert.True(r.Start >= -5.0001);
        DockLayoutEngine.Compute(Icons(5), 8, 265, 1, 2, 130, -500, 280, r);
        Assert.True(r.End <= 280.0001);
    }

    [Fact]
    public void Separador_e_widget_nao_ampliam()
    {
        var r = new LayoutResult();
        DockLayoutEngine.Compute([new(48, true), new(10, false), new(48, true)], 8, 60, 1, 2, 130, -500, 900, r);
        Assert.Equal(1, r.Scale[1]); Assert.True(r.Scale[0] > 1);
    }

    [Fact]
    public void Crescimento_maximo_cobre_o_pior_caso()
    {
        double g = DockLayoutEngine.MaxGrowth(48, 8, 2, 130), worst = 0; var r = new LayoutResult();
        for (double c = 0; c <= 1112; c += 1)
        { DockLayoutEngine.Compute(Icons(20), 8, c, 1, 2, 130, -5000, 9000, r); worst = Math.Max(worst, r.End - r.Start - r.BaseLength); }
        Assert.True(g >= worst, $"{g} < {worst}");
    }

    [Fact] public void Dock_vazia_nao_falha() { var r = new LayoutResult(); DockLayoutEngine.Compute([], 8, 0, 1, 2, 100, 0, 100, r); Assert.Equal(0, r.BaseLength); }

    [Theory] [InlineData(1920, 48)] [InlineData(800, 25)]
    public void Icones_encolhem_para_caber(double available, double expected) =>
        Assert.Equal(expected, DockLayoutEngine.FitIconSize(48, 24, 0, 24, 8, available));

    [Theory]
    [InlineData(DockSide.Bottom, 100, 1002)] [InlineData(DockSide.Top, 100, 10)]
    [InlineData(DockSide.Left, 10, 100)] [InlineData(DockSide.Right, 1842, 100)]
    public void Posiciona_nos_quatro_lados(DockSide s, double x, double y)
    { var r = DockLayoutEngine.Place(s, 1920, 1080, 100, 500, 10, 68); Assert.Equal((x, y), (r.X, r.Y)); }

    [Theory] [InlineData(DockAlignment.Start, 10)] [InlineData(DockAlignment.Center, 710)] [InlineData(DockAlignment.End, 1410)]
    public void Alinha(DockAlignment a, double e) => Assert.Equal(e, DockLayoutEngine.StripStart(a, 1920, 500, 10));
}

public class VisibilityTests
{
    private readonly BehaviorSettings _b = new() { Mode = VisibilityMode.AutoHide, ShowDelayMs = 100, HideDelayMs = 400, SmartHideDelayMs = 200, FullscreenDelayMs = 150 };

    [Fact]
    public void Ocultacao_automatica_respeita_atrasos()
    {
        var v = new VisibilityController();
        Assert.Equal(400, v.Update(_b, default, 0)); Assert.True(v.Visible);
        Assert.Equal(100, v.Update(_b, default, 300));
        v.Update(_b, default, 400); Assert.False(v.Visible);
        Assert.Equal(100, v.Update(_b, new() { PointerOnEdge = true }, 500));
        v.Update(_b, default, 550);                                       // saiu antes do tempo
        v.Update(_b, new() { PointerOnEdge = true }, 580); Assert.False(v.Visible);
        v.Update(_b, new() { PointerOnEdge = true }, 680); Assert.True(v.Visible);
    }

    [Fact]
    public void Sempre_visivel_some_so_em_tela_cheia()
    {
        _b.Mode = VisibilityMode.AlwaysVisible; var v = new VisibilityController();
        Assert.Equal(-1, v.Update(_b, new() { WindowOverlaps = true }, 0));
        v.Update(_b, new() { Fullscreen = true }, 0); v.Update(_b, new() { Fullscreen = true }, 150); Assert.False(v.Visible);
        v.Update(_b, new() { Fullscreen = true, PointerOnEdge = true }, 900); Assert.False(v.Visible);
        v.Update(_b, default, 1000); Assert.True(v.Visible);
        _b.HideOnFullscreen = false; v.Update(_b, new() { Fullscreen = true }, 2000); Assert.True(v.Visible);
    }

    [Fact]
    public void Ocultacao_inteligente_segue_sobreposicao()
    {
        _b.Mode = VisibilityMode.SmartHide; var v = new VisibilityController();
        Assert.Equal(-1, v.Update(_b, default, 0));
        v.Update(_b, new() { WindowOverlaps = true }, 0); v.Update(_b, new() { WindowOverlaps = true }, 200); Assert.False(v.Visible);
        v.Update(_b, default, 300); v.Update(_b, default, 500); Assert.True(v.Visible);
    }

    [Fact]
    public void Menu_aberto_mantem_e_usuario_pode_ocultar()
    {
        var v = new VisibilityController(); v.Update(_b, new() { Held = true }, 99999); Assert.True(v.Visible);
        v.Update(_b, new() { UserHidden = true, Held = true }, 0); Assert.False(v.Visible);
    }

    [Fact]
    public void Tela_cheia_oculta_o_ponteiro_revela_e_fechar_traz_de_volta()
    {
        _b.Mode = VisibilityMode.FullscreenHide; var v = new VisibilityController(); VisibilityInput full = new() { WindowOverlaps = true, Fullscreen = true }, edge = full with { PointerOnEdge = true };
        Assert.Equal(-1, v.Update(_b, default, 0)); Assert.True(v.Visible);
        v.Update(_b, full, 0); v.Update(_b, full, 200); Assert.False(v.Visible);
        v.Update(_b, edge, 1000); v.Update(_b, edge, 1200); Assert.True(v.Visible);
        v.Update(_b, full, 2000); v.Update(_b, full, 2600); Assert.False(v.Visible);
        v.Update(_b, default, 3000); v.Update(_b, default, 3300); Assert.True(v.Visible);
    }

    [Fact]
    public void Configuracao_antiga_passa_a_ocultar_em_tela_cheia_e_a_escolha_nova_e_mantida()
    {
        var s = DefaultSettings.Create(); s.Schema = 2; s.ActiveProfile.Behavior.Mode = VisibilityMode.AlwaysVisible;
        s = SettingsStore.Deserialize(SettingsStore.Serialize(s)); Assert.Equal(VisibilityMode.FullscreenHide, s.ActiveProfile.Behavior.Mode);
        s.ActiveProfile.Behavior.Mode = VisibilityMode.AlwaysVisible;
        s = SettingsStore.Deserialize(SettingsStore.Serialize(s)); Assert.Equal(VisibilityMode.AlwaysVisible, s.ActiveProfile.Behavior.Mode);
    }
}

public class ValidatorTests
{
    private static ValidationResult V(DockItemKind k, string t, bool exists = true) => TargetValidator.Validate(new() { Kind = k, Target = t }, _ => exists, _ => exists);

    [Theory]
    [InlineData(DockItemKind.Url, "https://a.com", true)] [InlineData(DockItemKind.Url, "javascript:alert(1)", false)]
    [InlineData(DockItemKind.Url, "file:///c:/x.exe", false)] [InlineData(DockItemKind.Url, "sem esquema", false)]
    [InlineData(DockItemKind.Network, @"\\srv\pasta", true)] [InlineData(DockItemKind.Network, @"C:\x", false)] [InlineData(DockItemKind.Network, @"\\?\C:\x", false)]
    [InlineData(DockItemKind.App, @"C:\a.exe", true)] [InlineData(DockItemKind.App, "a.exe", false)] [InlineData(DockItemKind.App, "", false)]
    [InlineData(DockItemKind.App, "C:\\a\n.exe", false)] [InlineData(DockItemKind.StoreApp, "Pkg_1!App", true)] [InlineData(DockItemKind.StoreApp, "a\" /x", false)]
    public void Valida(DockItemKind k, string t, bool ok) => Assert.Equal(ok, V(k, t).Ok);

    [Fact] public void Arquivo_ausente_falha() => Assert.False(V(DockItemKind.File, @"C:\x.txt", false).Ok);
    [Fact] public void Script_gera_aviso() => Assert.NotNull(V(DockItemKind.App, @"C:\x.ps1").Warning);

    [Theory]
    [InlineData(@"C:\a.exe", DockItemKind.App)] [InlineData(@"C:\a.docx", DockItemKind.File)] [InlineData(@"\\s\p", DockItemKind.Network)] [InlineData("https://x.y", DockItemKind.Url)]
    public void Descobre_tipo(string t, DockItemKind k) => Assert.Equal(k, TargetValidator.Guess(t, _ => false));
}

public class LauncherTests
{
    [Theory] [InlineData("Edição de Vídeo", "edicao")] [InlineData("Visual Studio Code", "vsc")] [InlineData("Google Chrome", "chrom")] [InlineData("Configurações", "config")] [InlineData("Microsoft Excel", "excel micro")]
    public void Encontra(string nome, string busca) => Assert.True(TextSearch.Score(TextSearch.Fold(nome), TextSearch.Fold(busca)) > 0);

    [Fact] public void Nao_encontra_absurdos() => Assert.Equal(0, TextSearch.Score("calculadora", "xyz"));

    [Fact]
    public void Prefixo_vence_meio_e_uso_desempata()
    {
        string[] l = ["Explorador", "Word", "Password Safe", "WordPad"];
        Assert.Equal("Word", TextSearch.Rank(l, "word", TextSearch.Fold, _ => 0, 9)[0]);
        Assert.Equal("b x", TextSearch.Rank(["a x", "b x"], "x", s => s, s => s == "b x" ? 30 : 0, 9)[0]);
    }

    [Theory]
    [InlineData("Visual Studio Code", "Desenvolvimento")] [InlineData("Microsoft Excel", "Escritório")] [InlineData("Google Chrome", "Internet")] [InlineData("PuTTY", "Redes e acesso remoto")]
    [InlineData("Segurança do Windows", "Segurança")] [InlineData("Spotify", "Mídia")] [InlineData("Aplicativo Qualquer", "Outros")] [InlineData("Observador", "Outros")]
    public void Categoriza(string n, string c) => Assert.Equal(c, AppCategorizer.Categorize(n));

    [Fact]
    public void Uso_ordena_recentes_e_persiste()
    {
        using var t = new TempDir(); var u = new UsageStore(t.File("u.json"));
        u.Record("a", "A"); Thread.Sleep(5); u.Record("b", "B"); u.Record("", "ignorado");
        Assert.Equal(["b", "a"], new UsageStore(t.File("u.json")).Recent(5).Select(x => x.Id));
        u.Clear(); Assert.Empty(new UsageStore(t.File("u.json")).Recent(5));
    }
}

public class ThemeTests
{
    [Fact]
    public void Temas_de_fabrica_tem_contraste_legivel()
    {
        Assert.Equal(6, ThemeCatalog.BuiltIn.Count);
        foreach (var t in ThemeCatalog.BuiltIn)
        {
            foreach (var bg in new[] { t.Background, t.Surface, t.Card })
                Assert.True(Rgba.Contrast(Rgba.Parse(t.Text), Rgba.Parse(bg)) >= 7, $"{t.Name}: texto sobre {bg}");
            Assert.True(Rgba.Contrast(Rgba.Parse(t.Accent), Rgba.Parse(t.Card)) >= 4.5, $"{t.Name}: destaque");
        }
    }

    [Fact]
    public void Editar_tema_de_fabrica_cria_personalizado()
    {
        var s = DefaultSettings.Create(); var e = ThemeCatalog.EnsureEditable(s, ThemeCatalog.BuiltIn[0]); e.Accent = "#FF0000";
        Assert.Equal("#4FD1C5", ThemeCatalog.BuiltIn[0].Accent); Assert.Single(s.CustomThemes);
        Assert.Same(e, ThemeCatalog.EnsureEditable(s, e));
        ThemeCatalog.EnsureEditable(s, ThemeCatalog.BuiltIn[1]); Assert.Single(s.CustomThemes);
    }

    [Fact]
    public void Exporta_e_importa_com_nome_unico()
    {
        var i = ThemeCatalog.Import(ThemeCatalog.Export(ThemeCatalog.BuiltIn[4]), []);
        Assert.Equal("Nexo Neon (2)", i.Name); Assert.Equal(ThemeCatalog.BuiltIn[4].Accent, i.Accent); Assert.False(i.BuiltIn);
        Assert.Throws<InvalidDataException>(() => ThemeCatalog.Import("""{"Name":"x","Accent":"azul"}""", []));
        Assert.Throws<InvalidDataException>(() => ThemeCatalog.Import("[]", []));
    }

    [Fact]
    public void Acompanha_tema_do_windows()
    {
        var s = DefaultSettings.Create(); s.General.FollowWindowsTheme = true;
        Assert.Equal("nexo-light", ThemeCatalog.Resolve(s, true).Id); Assert.Equal("nexo-dark", ThemeCatalog.Resolve(s, false).Id);
    }
}

public class SafetyTests
{
    [Fact]
    public void Protecao_contra_laco_de_falhas()
    {
        using var t = new TempDir(); var g = new CrashLoopGuard(t.File("f.json")); var n = new DateTime(2026, 1, 1);
        Assert.Equal([CrashDecision.Restart, CrashDecision.Restart, CrashDecision.RestartInSafeMode, CrashDecision.RestartInSafeMode, CrashDecision.StayDown],
            Enumerable.Range(0, 5).Select(i => g.Register(n.AddSeconds(i * 10))));
        Assert.Equal(CrashDecision.Restart, g.Register(n.AddMinutes(10)));
    }

    [Fact]
    public void Estado_de_integracao_sobrevive_e_tolera_corrupcao()
    {
        using var t = new TempDir(); var f = t.File("i.json");
        new IntegrationState { TaskbarHidden = true, OriginalTaskbarState = 1 }.Write(f);
        Assert.Equal(1, IntegrationState.Read(f)!.OriginalTaskbarState);
        File.WriteAllText(f, "{"); Assert.Null(IntegrationState.Read(f));
    }

    [Fact]
    public void Atualizacao_exige_assinatura_valida()
    {
        using var k = ECDsa.Create(ECCurve.NamedCurves.nistP256); using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var m = new UpdateManifest { Version = "2.0.0", Url = "https://x/y.exe", Sha256 = new string('a', 64) };
        m.Signature = UpdateVerifier.Sign(m, k.ExportPkcs8PrivateKeyPem());
        Assert.True(UpdateVerifier.VerifySignature(m, k.ExportSubjectPublicKeyInfoPem()));
        Assert.False(UpdateVerifier.VerifySignature(m, other.ExportSubjectPublicKeyInfoPem()));
        m.Url = "https://mal/y.exe"; Assert.False(UpdateVerifier.VerifySignature(m, k.ExportSubjectPublicKeyInfoPem()));
        m.Signature = "%%"; Assert.False(UpdateVerifier.VerifySignature(m, k.ExportSubjectPublicKeyInfoPem()));
        Assert.True(UpdateVerifier.IsNewer("1.0.1", new(1, 0, 0))); Assert.False(UpdateVerifier.IsNewer("1.0.0", new(1, 0, 0)));
        Assert.False(UpdateVerifier.IsAllowedUrl("http://x/y")); Assert.False(UpdateVerifier.HashMatches("", ""));
    }

    [Fact]
    public void Notas_adulteradas_sao_recusadas_e_versoes_antigas_continuam_aceitando()
    {
        using var k = ECDsa.Create(ECCurve.NamedCurves.nistP256); string pri = k.ExportPkcs8PrivateKeyPem(), pub = k.ExportSubjectPublicKeyInfoPem();
        var m = new UpdateManifest { Version = "2.0.0", Url = "https://x/y.exe", Sha256 = new string('a', 64), Notes = "Melhorias" };
        m.Signature = UpdateVerifier.Sign(m, pri); Assert.False(UpdateVerifier.VerifyAll(m, pub));
        m.NotesSignature = UpdateVerifier.SignNotes(m, pri); Assert.True(UpdateVerifier.VerifyAll(m, pub));
        m.Notes = "Outra coisa"; Assert.False(UpdateVerifier.VerifyAll(m, pub)); Assert.True(UpdateVerifier.VerifySignature(m, pub)); // 1.4.0
        Assert.True(UpdateVerifier.IsAllowedUrl(UpdateVerifier.OfficialManifest));
    }

    [Fact]
    public void Mensagens_de_erro_da_atualizacao()
    {
        static HttpRequestException H(HttpRequestError e, System.Net.HttpStatusCode? c = null) => new(e, "x", null, c);
        Assert.Contains("Sem conexão", UpdateErrors.Message(H(HttpRequestError.NameResolutionError), false));
        Assert.Contains("acessar o GitHub", UpdateErrors.Message(H(HttpRequestError.ConnectionError), false));
        Assert.Contains("acessar o GitHub", UpdateErrors.Message(new TaskCanceledException(), false));
        Assert.Contains("indisponível", UpdateErrors.Message(H(HttpRequestError.Unknown, System.Net.HttpStatusCode.BadGateway), false));
        Assert.Contains("consultar", UpdateErrors.Message(H(HttpRequestError.Unknown, System.Net.HttpStatusCode.NotFound), false));
        Assert.Contains("download", UpdateErrors.Message(H(HttpRequestError.ConnectionError), true));
        Assert.Equal(UpdateErrors.NoSpace, UpdateErrors.Message(new IOException("x", unchecked((int)0x80070070)), true));
        Assert.Equal("motivo", UpdateErrors.Message(new InvalidDataException("motivo"), true));
    }

    [Fact]
    public void Configuracao_da_versao_1_4_continua_legivel()
    {
        var json = SettingsStore.Serialize(DefaultSettings.Create()).Replace("\"Hotkeys\":", "\"Updates\": { \"ManifestUrl\": \"https://x/y\", \"LastCheck\": \"01/01/2026\" }, \"Hotkeys\":");
        Assert.Contains("ManifestUrl", json); Assert.NotEmpty(SettingsStore.Deserialize(json).Profiles);
    }

    [Theory]
    [InlineData("Ctrl+Alt+Space", true)] [InlineData("Win+F5", true)] [InlineData("F9", true)] [InlineData("A", false)] [InlineData("Shift+A", false)] [InlineData("Ctrl+", false)] [InlineData("Ctrl+A+B", false)]
    public void Atalhos(string s, bool ok) => Assert.Equal(ok, Hotkey.TryParse(s, out _));

    [Theory]
    [InlineData(10)] [InlineData(140)] [InlineData(270)]
    public void Dock_cheia_nao_empurra_itens_para_fora(double cursor)
    {
        var r = new LayoutResult(); DockLayoutEngine.Compute(Enumerable.Repeat(new Slot(48, true), 5).ToArray(), 8, cursor, 1, 2, 130, -10, 290, r); // faixa de 272 em 300
        double room = 300 - r.BaseLength; Assert.True(room >= 0);
        Assert.InRange(r.Start, -10.001, 290); Assert.InRange(r.End, 0, 290.001);
        Assert.InRange(r.End - r.Start - r.BaseLength, 0, room + .001);
    }

    [Fact]
    public void Log_rotaciona()
    {
        using var t = new TempDir(); Log.Directory = t.Path; Log.FileName = "t.log";
        for (int i = 0; i < 12; i++) Log.Info(new string('x', 100_000));
        Log.Directory = null; Assert.True(File.Exists(t.File("t.log.1")));
    }
}

public class ExtrasTests
{
    private static string Kinds(IEnumerable<DockItem> l) => string.Join(' ', l.Select(i => i.Kind == DockItemKind.Widget ? i.Widget.ToString() : i.Kind.ToString()));

    [Fact]
    public void Dock_nova_tem_lupa_e_nao_tem_logotipo()
    {
        var l = DefaultSettings.StandardItems();
        Assert.Equal(DockItemKind.Search, l[0].Kind); Assert.DoesNotContain(l, i => i.Kind == DockItemKind.Launcher);
    }

    [Fact]
    public void Configuracao_antiga_troca_logotipo_por_lupa_uma_unica_vez()
    {
        var s = DefaultSettings.Create(); var d = s.ActiveProfile.Main; d.Items[0] = new() { Kind = DockItemKind.Launcher }; s.Schema = 1; int n = d.Items.Count;
        s = SettingsNormalizer.Normalize(s);
        Assert.Equal((DockItemKind.Search, n), (d.Items[0].Kind, d.Items.Count));
        DockExtras.Set(d.Items, true, "Nexo Launcher", DockItemKind.Launcher); SettingsNormalizer.Normalize(s);
        Assert.Equal(DockItemKind.Launcher, d.Items[0].Kind); // religado pelo usuário: permanece
    }

    [Fact]
    public void Religar_devolve_posicao_e_opcoes()
    {
        var l = DefaultSettings.StandardItems(); var before = Kinds(l); l[^1].Options!.ShowSeconds = true;
        foreach (var w in new[] { WidgetKind.Clock, WidgetKind.Volume }) DockExtras.Set(l, false, "", DockItemKind.Widget, w);
        Assert.False(DockExtras.Has(l, DockItemKind.Widget, WidgetKind.Volume));
        foreach (var w in new[] { WidgetKind.Clock, WidgetKind.Volume }) DockExtras.Set(l, true, "", DockItemKind.Widget, w);
        Assert.Equal(before, Kinds(l)); Assert.True(l[^1].Options!.ShowSeconds);
    }

    [Fact]
    public void Desligar_tudo_nao_deixa_separador_solto()
    {
        var l = DefaultSettings.StandardItems(); var before = Kinds(l);
        var all = l.Where(i => i.Kind is DockItemKind.Search or DockItemKind.Recents or DockItemKind.RecycleBin or DockItemKind.Widget).Select(i => (i.Kind, i.Widget)).ToList();
        foreach (var (k, w) in all) DockExtras.Set(l, false, "", k, w);
        Assert.All(l, i => Assert.True(i.IsLaunchable));
        foreach (var (k, w) in all) DockExtras.Set(l, true, "", k, w);
        Assert.Equal(before, Kinds(l));
    }
}

public class SizingTests
{
    [Fact]
    public void Tamanhos_respeitam_limites_e_voltam_ao_padrao()
    {
        var l = new LayoutSettings { IconSize = 999, Padding = 999 }; Assert.Equal((128, 40), (l.IconSize, l.Padding));
        l.IconSize = 1; l.Padding = 0; Assert.Equal((24, 2), (l.IconSize, l.Padding));
        DockSizing.Reset(l); Assert.Equal((48, 9), (l.IconSize, l.Padding));
    }

    [Fact]
    public void Separadores_entram_ao_lado_do_item_e_saem_todos()
    {
        var l = DefaultSettings.StandardItems(); int n = l.Count(i => i.Kind != DockItemKind.Separator); var x = l[0];
        DockSizing.AddSeparator(l, x, true); Assert.Equal(DockItemKind.Separator, l[1].Kind);
        DockSizing.AddSeparator(l, l[^1], false); Assert.Equal(DockItemKind.Separator, l[^2].Kind);
        DockSizing.RemoveSeparators(l); Assert.Equal(n, l.Count); Assert.Same(x, l[0]);
    }

    [Fact]
    public void Separador_automatico_nao_duplica_o_manual_nem_divide_os_widgets()
    {
        DockItem a = new(), s = new() { Kind = DockItemKind.Separator }, w = new() { Kind = DockItemKind.Widget };
        Assert.True(DockSizing.NeedsSeparator(a, new())); Assert.True(DockSizing.NeedsSeparator(a, w));
        Assert.False(DockSizing.NeedsSeparator(a, s)); Assert.False(DockSizing.NeedsSeparator(s, a)); Assert.False(DockSizing.NeedsSeparator(w, w));
    }
}
