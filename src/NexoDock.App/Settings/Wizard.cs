using System.Windows;
using System.Windows.Controls;
using NexoDock.App.Controls;
using NexoDock.App.Services;
using NexoDock.Core.Models;
using NexoDock.Core.Services;

namespace NexoDock.App.Settings;

/// <summary>Assistente de configuração inicial. Mostra cada escolha ao vivo na dock; nada muda no Windows sem consentimento.</summary>
public static class Wizard
{
    private static bool _open;
    public static void Run()
    {
        if (_open) return; _open = true; var s = Nx.Settings; int step = 0; bool replace = s.General.ReplaceTaskbar, auto = s.General.StartWithWindows || (!s.FirstRunDone && !AppPaths.IsPortable), done = false; var body = new StackPanel { MinHeight = 286 }; var foot = new Grid { Margin = new(0, 18, 0, 0) }; var all = new StackPanel(); all.Children.Add(body); all.Children.Add(foot); Window w = null!;
        void Render()
        {
            body.Children.Clear(); foot.Children.Clear(); switch (step)
            {
                case 0: body.Children.Add(new Image { Source = IconService.Logo, Width = 88, Height = 88, Margin = new(0, 14, 0, 18) }); body.Children.Add(Ui.Text("Boas-vindas ao Nexo Dock", 22, w: FontWeights.SemiBold).With(t => t.TextAlignment = TextAlignment.Center)); body.Children.Add(Ui.Text("Em três passos você escolhe o visual, a posição e o quanto ele se integra ao Windows. Tudo pode ser mudado depois.", 13.5, true).With(t => { t.TextAlignment = TextAlignment.Center; t.Margin = new(30, 8, 30, 0); t.LineHeight = 21; })); break;
                case 1: Head("Escolha um tema", "A dock muda enquanto você experimenta."); var g = new WrapPanel(); foreach (var t in ThemeCatalog.BuiltIn) { var b = Ui.Button(t.Name, () => { s.General.FollowWindowsTheme = false; s.ActiveProfile.ThemeId = t.Id; Render(); }); var r = new StackPanel { Orientation = Orientation.Horizontal, Width = 208 }; r.Children.Add(new Border { Width = 30, Height = 30, CornerRadius = new(8), Background = Core.Rgba.Parse(t.Background).ToBrush(), BorderBrush = Core.Rgba.Parse(t.Accent).ToBrush(), BorderThickness = new(2.5), Margin = new(0, 0, 12, 0) }); r.Children.Add(new TextBlock { Text = t.Name, VerticalAlignment = VerticalAlignment.Center }); b.Content = r; b.Padding = new(12, 10, 12, 10); b.Margin = new(0, 0, 8, 8); if (!s.General.FollowWindowsTheme && s.ActiveProfile.ThemeId == t.Id) b.SetResourceReference(Control.BorderBrushProperty, "Nx.Accent"); g.Children.Add(b); } body.Children.Add(g); var f = Bind.Toggle(s.General, nameof(s.General.FollowWindowsTheme)); f.Content = "Acompanhar o tema claro ou escuro do Windows"; f.Margin = new(2, 10, 0, 0); body.Children.Add(f); break;
                case 2: Head("Onde a dock deve ficar?", "Você pode mudar isso depois, em Configurações → Tamanho e posição."); var l = s.ActiveProfile.Main.Layout; body.Children.Add(new SettingRow { Title = "Lado", Content = Bind.Combo(l, nameof(l.Side), (DockSide.Bottom, "Inferior"), (DockSide.Top, "Superior"), (DockSide.Left, "Esquerdo"), (DockSide.Right, "Direito")) }); body.Children.Add(new SettingRow { Title = "Alinhamento", Content = Bind.Combo(l, nameof(l.Alignment), (DockAlignment.Start, "Início"), (DockAlignment.Center, "Centro"), (DockAlignment.End, "Final"), (DockAlignment.Fill, "Ocupar todo o lado")) }); body.Children.Add(new SettingRow { Title = "Tamanho dos ícones", Content = Bind.Slider(l, nameof(l.IconSize), 24, 96, 2, v => $"{v:0} px") }); break;
                case 3: Head("Integração com o Windows", "Nada é removido do sistema, e tudo volta ao normal ao fechar o Nexo Dock."); var c1 = new CheckBox { IsChecked = replace }; c1.Click += (_, _) => { if (c1.IsChecked == true && !Integration.ConfirmReplace()) c1.IsChecked = false; replace = c1.IsChecked == true; }; body.Children.Add(new SettingRow { Title = "Substituir a barra de tarefas", Description = "Oculta a barra original e faz a tecla Windows abrir o Nexo Launcher.", Content = c1 }); var c2 = new CheckBox { IsChecked = auto }; c2.Click += (_, _) => auto = c2.IsChecked == true; body.Children.Add(new SettingRow { Title = "Iniciar com o Windows", Description = "Somente para o seu usuário, sem administrador.", Content = c2 }); body.Children.Add(Ui.Text($"Se algo der errado: {s.Hotkeys.EmergencyRestore} restaura a interface original a qualquer momento.", 12.5, true).With(t => t.Margin = new(4, 8, 0, 0))); break;
            }
            var dots = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; for (int i = 0; i < 4; i++) dots.Children.Add(new Border { Width = i == step ? 20 : 7, Height = 7, CornerRadius = new(3.5), Margin = new(0, 0, 6, 0) }.Themed(Border.BackgroundProperty, i == step ? "Nx.Accent" : "Nx.StrokeStrong")); foot.Children.Add(dots);
            var bt = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; if (step > 0) bt.Children.Add(Ui.Button("Voltar", () => { step--; Render(); })); var nx = Ui.Button(step == 3 ? "Concluir" : step == 0 ? "Começar" : "Continuar", () => { if (step < 3) { step++; Render(); } else { done = true; w.Close(); } }, "Primary"); nx.Margin = new(8, 0, 0, 0); nx.MinWidth = 110; nx.IsDefault = true; bt.Children.Add(nx); foot.Children.Add(bt);
        }
        void Head(string t, string d) { body.Children.Add(Ui.Text(t, 18, w: FontWeights.SemiBold)); body.Children.Add(Ui.Text(d, 13, true).With(x => x.Margin = new(0, 4, 0, 18))); }
        Render(); w = Dialogs.Create("Configuração inicial", all, 540); w.ShowInTaskbar = true;
        // Fechar no meio mantém os padrões seguros: nenhuma integração é ligada sem concluir.
        w.Closed += (_, _) => { _open = false; if (Nx.ShuttingDown) return; /* encerrar não é responder: ele volta na próxima abertura */ if (done) { s.General.ReplaceTaskbar = s.General.ReplaceStartKey = replace; s.General.StartWithWindows = auto; } s.FirstRunDone = true; Nx.SaveNow(); Nx.ApplySettings(); if (done) Toast.Show($"Tudo pronto. {s.Hotkeys.OpenLauncher.Replace("Space", "Espaço")} abre o Nexo Launcher.", "check"); }; w.Show();
    }
}
