using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using NexoDock.App.Controls;
using NexoDock.App.Services;
using NexoDock.Core.Services;

namespace NexoDock.App.Settings;

/// <summary>O botão "Verificar atualizações" e a janela de confirmação, que também mostra o progresso.</summary>
public static class UpdateFlow
{
    private static bool _busy;

    public static SettingRow Row()
    {
        var status = Ui.Text("", 12.5, true).With(t => { t.TextWrapping = TextWrapping.Wrap; t.MaxWidth = 250; t.TextAlignment = TextAlignment.Right; t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new(0, 0, 12, 0); });
        System.Windows.Automation.AutomationProperties.SetLiveSetting(status, System.Windows.Automation.AutomationLiveSetting.Polite);
        Button b = null!; b = Ui.Button("Verificar atualizações", async () =>
        {
            if (_busy) return;
            _busy = true; b.IsEnabled = false; status.Text = "Verificando…";
            try
            {
                var m = await Updater.CheckAsync();
                status.Text = m is null ? "Você está utilizando a versão mais recente do Nexo Dock." : "";
                if (m is not null) Offer(m);
            }
            catch (Exception e) when (Expected(e)) { Log.Error("Verificação de atualizações", e); status.Text = UpdateErrors.Message(e, false); }
            finally { _busy = false; b.IsEnabled = true; }
        });
        var line = new StackPanel { Orientation = Orientation.Horizontal }; line.Children.Add(status); line.Children.Add(b);
        return new() { Title = "Atualizações", Description = $"Versão instalada: {Nx.Version}", Content = line };
    }

    private static bool Expected(Exception e) => e is HttpRequestException or IOException or InvalidDataException or OperationCanceledException or TimeoutException or UnauthorizedAccessException or Win32Exception;

    private static void Offer(UpdateManifest m)
    {
        var body = new StackPanel();
        body.Children.Add(Ui.Text($"O Nexo Dock {m.Version} está pronto para ser instalado. Suas configurações serão mantidas.").With(t => t.TextWrapping = TextWrapping.Wrap));
        if (m.Notes.Length > 0) body.Children.Add(new ScrollViewer { MaxHeight = 220, Margin = new(0, 14, 0, 0), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = Ui.Text(m.Notes, 13, true).With(t => t.TextWrapping = TextWrapping.Wrap) });
        var fill = new Border { CornerRadius = new(3), HorizontalAlignment = HorizontalAlignment.Left, Width = 0 }.Themed(Border.BackgroundProperty, "Nx.Accent");
        var track = new Border { Height = 6, CornerRadius = new(3), Child = fill, Margin = new(0, 18, 0, 8), Visibility = Visibility.Collapsed }.Themed(Border.BackgroundProperty, "Nx.Stroke");
        var status = Ui.Text("", 12.5, true).With(t => { t.TextWrapping = TextWrapping.Wrap; t.Visibility = Visibility.Collapsed; });
        System.Windows.Automation.AutomationProperties.SetLiveSetting(status, System.Windows.Automation.AutomationLiveSetting.Polite);
        body.Children.Add(track); body.Children.Add(status);

        CancellationTokenSource? cts = null; bool installing = false; Window w = null!; Button yes = null!, no = null!;
        void Say(string t) { status.Text = t; status.Visibility = Visibility.Visible; status.Margin = new(0, track.Visibility == Visibility.Visible ? 0 : 14, 0, 0); }
        yes = Ui.Button("Atualizar agora", async () =>
        {
            yes.IsEnabled = false; no.Content = "Cancelar"; track.Visibility = Visibility.Visible; fill.Width = 0; Say("Baixando… 0%");
            cts = new(); Updater.Active = true;
            try
            {
                var setup = await Updater.DownloadAsync(m, new Progress<double>(p => { if (cts is null || installing) return; fill.Width = track.ActualWidth * p; status.Text = $"Baixando… {Math.Floor(p * 100):0}%"; }), cts.Token);
                cts.Token.ThrowIfCancellationRequested();
                installing = true; no.IsEnabled = false; Say("Instalando… O Nexo Dock será reiniciado.");
                using var p = await Task.Run(() => Updater.Install(setup));
                await p.WaitForExitAsync(); // no caminho normal, a dock é encerrada pelo instalador antes disto
                throw new IOException($"O instalador terminou com o código {p.ExitCode} sem reiniciar a dock.");
            }
            catch (OperationCanceledException) when (cts.IsCancellationRequested) { Log.Info("Atualização cancelada."); w.Close(); }
            catch (Exception e) when (Expected(e))
            {
                Log.Error("Atualização não concluída", e); track.Visibility = Visibility.Collapsed;
                Say(installing ? "A instalação não foi concluída. A versão atual continua em uso." : UpdateErrors.Message(e, true));
            }
            finally { installing = false; Updater.Active = false; cts?.Dispose(); cts = null; yes.IsEnabled = no.IsEnabled = true; no.Content = "Agora não"; }
        }, "Primary");
        no = Ui.Button("Agora não", () => { if (cts is not null) cts.Cancel(); else w.Close(); });
        body.Children.Add(Dialogs.Buttons(no, yes));
        w = Dialogs.Create($"Versão {m.Version} disponível", body, 480);
        w.Closing += (_, e) => { if (Nx.ShuttingDown) return; if (installing) e.Cancel = true; else cts?.Cancel(); };
        w.ShowDialog();
    }
}
