using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Media;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Limpador_USB.Models;
using Limpador_USB.Services;
using Limpador_USB.Views;

namespace Limpador_USB;

public partial class MainWindow : Window
{
    private readonly PostoLimpeza _posto = new();
    private readonly ConfigService _configService = new();
    private readonly HistoricoService _historico = new();
    private readonly DispatcherTimer _pollTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly DispatcherTimer _secondTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly DispatcherTimer _demoTimer = new() { Interval = TimeSpan.FromSeconds(3) };
    private readonly Demonstracao? _demo;
    private readonly Func<Task<List<UsbDisk>>> _fonteDiscos;
    private readonly Func<IReadOnlyList<string>, Task<(bool success, string output)>> _executor;
    private Configuracao _config = new();
    private bool _polling;
    private bool _settingsOpen;
    private bool _modalOpen;
    private bool _autoAvisado;
    private bool _updatingToggle;
    private int _dots;
    private int _limposHoje;
    private string _logPath = string.Empty;
    private string _falhaConsulta = string.Empty;
    private int _pollVersion;

    public MainWindow() : this(null, null) { }

    internal MainWindow(Func<Task<List<UsbDisk>>>? fonteDiscos,
        Func<IReadOnlyList<string>, Task<(bool success, string output)>>? executor)
    {
        _demo = Demonstracao.Criar(Environment.GetCommandLineArgs().Skip(1));
        _fonteDiscos = fonteDiscos ?? _demo?.FonteDiscos ?? DiskService.GetUsbDisksAsync;
        _executor = executor ?? _demo?.Executor ?? (commands => DiskpartService.ExecuteDiskpartAsync(commands.ToList()));
        InitializeComponent();
        if (_demo != null)
        {
            Title += " — DEMONSTRAÇÃO";
            DemoBanner.Visibility = Visibility.Visible;
        }
        _pollTimer.Tick += async (_, _) => await PollAsync();
        _secondTimer.Tick += async (_, _) =>
        {
            if (_modalOpen || _settingsOpen || _demo != null) return;
            if (_posto.Estado == EstadoPosto.Contagem && _posto.Tique()) await ExecutarAsync();
            else { _dots = (_dots + 1) % 4; Render(); }
        };
        _demoTimer.Tick += (_, _) =>
        {
            if (_modalOpen || _settingsOpen || _demo == null || _demo.Congelada) return;
            _demo.Avancar(_posto);
            _logPath = _posto.Estado == EstadoPosto.Erro ? Demonstracao.CaminhoLogFalso : "";
            Render();
            _demoTimer.Interval = _posto.Estado == EstadoPosto.Contagem ? TimeSpan.FromMilliseconds(600) : TimeSpan.FromSeconds(3);
        };
        Loaded += async (_, _) =>
        {
            if (_demo != null)
            {
                _config = Demonstracao.ConfiguracaoFalsa;
                _limposHoje = 128;
                TxtLast.Text = $"Último: {Demonstracao.DiscoFalso().FriendlyName} às 14:35";
                _logPath = Demonstracao.CaminhoLogFalso;
                if (_demo.Congelada) _demo.MostrarFixo(_posto);
                else { _demo.Avancar(_posto); _demoTimer.Start(); }
                Render();
                if (_demo.EstadoFixo?.Equals("Configuracoes", StringComparison.OrdinalIgnoreCase) == true)
                    _ = Dispatcher.BeginInvoke(new Action(() => Settings_Click(this, new RoutedEventArgs())));
                return;
            }
            _config = await _configService.LerAsync();
            _limposHoje = await _historico.ContarSucessosAsync(DateTime.Now);
            TxtCount.Text = $"Limpos hoje: {_limposHoje}";
            Render();
            _pollTimer.Start();
            _secondTimer.Start();
            await PollAsync();
        };
    }

    private async Task PollAsync()
    {
        if (_polling || _settingsOpen || _modalOpen || _demo != null || _posto.Estado == EstadoPosto.Limpando) return;
        _polling = true;
        var versao = _pollVersion;
        try
        {
            var disks = await _fonteDiscos();
            if (_settingsOpen || _modalOpen || versao != _pollVersion) return;
            _falhaConsulta = "";
            var before = _posto.Estado;
            _posto.ReceberPoll(disks);
            if (before != EstadoPosto.Contagem && _posto.Estado == EstadoPosto.Contagem)
            {
                _secondTimer.Stop();
                _secondTimer.Start();
            }
            Render();
        }
        catch (Exception ex)
        {
            if (versao == _pollVersion && !_modalOpen && !_settingsOpen)
            {
                _falhaConsulta = $"Falha ao consultar discos: {ex.Message}";
                Render();
            }
        }
        finally { _polling = false; }
    }

    private async void Primary_Click(object sender, RoutedEventArgs e)
    {
        if (_demo != null) return;
        if (_posto.Estado == EstadoPosto.Erro)
        {
            BtnPrimary.IsEnabled = false;
            _pollVersion++;
            try
            {
                // Releia antes de associar o clique a outro disco físico.
                _posto.ReceberPoll(await _fonteDiscos());
                _falhaConsulta = "";
                _posto.TentarDeNovo();
            }
            catch (Exception ex) { _falhaConsulta = $"Falha ao consultar discos: {ex.Message}"; }
            finally { _pollVersion++; BtnPrimary.IsEnabled = true; }
            Render();
        }
        else if (_posto.LimparManual()) await ExecutarAsync();
    }

    private void Secondary_Click(object sender, RoutedEventArgs e)
    {
        if (_demo != null) return;
        if (_posto.Estado == EstadoPosto.Contagem) _posto.CancelarContagem();
        else _posto.NaoLimpar();
        Render();
    }

    private void Auto_Changed(object sender, RoutedEventArgs e)
    {
        if (_updatingToggle || ToggleAuto == null) return;
        if (_demo != null) { _updatingToggle = true; ToggleAuto.IsChecked = false; _updatingToggle = false; return; }
        bool enabled = ToggleAuto.IsChecked == true;
        if (enabled && !_autoAvisado)
        {
            _modalOpen = true;
            _pollVersion++;
            _pollTimer.Stop();
            _secondTimer.Stop();
            MessageBoxResult result;
            try
            {
            result = MessageBox.Show(this,
                "Com a limpeza automática, todo HD conectado será apagado após 5 s. Pendrives continuam perguntando.",
                "Limpeza automática", MessageBoxButton.OKCancel, MessageBoxImage.Warning);
            }
            finally { _modalOpen = false; _pollTimer.Start(); _secondTimer.Start(); }
            if (result != MessageBoxResult.OK)
            {
                _updatingToggle = true;
                ToggleAuto.IsChecked = false;
                _updatingToggle = false;
                return;
            }
            _autoAvisado = true;
        }
        _posto.DefinirAutomatico(enabled);
        if (_posto.Estado == EstadoPosto.Contagem)
        {
            _secondTimer.Stop();
            _secondTimer.Start();
        }
        Render();
    }

    private async void Settings_Click(object sender, RoutedEventArgs e)
    {
        if (_settingsOpen || _modalOpen || _posto.Estado is EstadoPosto.Contagem or EstadoPosto.Limpando) return;
        _settingsOpen = true;
        _pollVersion++;
        BtnSettings.IsEnabled = false;
        _pollTimer.Stop();
        _secondTimer.Stop();
        _demoTimer.Stop();
        try
        {
            var letters = _demo != null ? new List<string> { "Automática", "E:", "F:", "G:" } :
                await Task.Run(DiskService.GetAvailableDriveLetters);
            var dialog = new SettingsWindow(_config, letters) { Owner = this };
            if (dialog.ShowDialog() == true)
            {
                _config = dialog.Configuracao;
                if (_demo == null) await _configService.SalvarAsync(_config);
                Render();
            }
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Configurações", MessageBoxButton.OK, MessageBoxImage.Error); }
        finally
        {
            _settingsOpen = false;
            _pollVersion++;
            if (_demo == null) { _pollTimer.Start(); _secondTimer.Start(); await PollAsync(); }
            else if (!_demo.Congelada) _demoTimer.Start();
            Render();
        }
    }

    private async Task ExecutarAsync()
    {
        if (_demo != null) return;
        var disk = _posto.Disco;
        if (disk == null || _posto.Estado != EstadoPosto.Limpando) return;
        _pollVersion++;
        var automatico = _posto.OperacaoAutomatica;
        var modo = _config.Modo;
        ToggleAuto.IsEnabled = false;
        BtnSettings.IsEnabled = false;
        Render();
        string output = string.Empty;
        string error = string.Empty;
        bool sucesso = false;
        try
        {
            if (modo == "format_quick" && _config.SistemaArquivos == "FAT32" && disk.SizeBytes > 32L * 1024 * 1024 * 1024)
                throw new InvalidOperationException("FAT32 não aceita disco maior que 32 GB; mude nas Configurações");

            // A desmontagem também afeta volumes: valide antes e novamente antes do diskpart.
            var beforeDismount = await _fonteDiscos();
            if (!_posto.Revalidar(beforeDismount))
                throw new InvalidOperationException("O disco mudou antes da limpeza; nada foi apagado");
            await DiskService.ForceDismountVolumesAsync(disk.Number);
            var latest = await _fonteDiscos();
            if (!_posto.Revalidar(latest))
                throw new InvalidOperationException("O disco mudou antes da limpeza; nada foi apagado");
            var commands = DiskpartService.BuildDiskpartCommands(disk.Number, modo, _config.SistemaArquivos, _config.Rotulo, _config.Letra);
            var result = await _executor(commands);
            output = result.output;
            if (!result.success) throw new InvalidOperationException("O diskpart não concluiu a limpeza.");
            sucesso = true;
            _limposHoje++;
            TxtCount.Text = $"Limpos hoje: {_limposHoje}";
            TxtLast.Text = $"Último: {disk.FriendlyName} às {DateTime.Now:HH:mm}";
            try { SystemSounds.Asterisk.Play(); } catch { }
        }
        catch (Exception ex)
        {
            error = ex.Message;
            try { _logPath = DiskpartService.SaveErrorLog($"{ex}\n\nSaída completa do diskpart:\n{output}"); }
            catch (Exception logEx) { _logPath = $"Falha ao gravar log: {logEx.Message}"; }
            try { SystemSounds.Hand.Play(); } catch { }
        }
        finally
        {
            try { await _historico.RegistrarAsync(disk, modo, sucesso, automatico, DateTime.Now); }
            catch (Exception ex) { MessageBox.Show(this, $"Falha ao gravar histórico: {ex.Message}", "Histórico", MessageBoxButton.OK, MessageBoxImage.Warning); }
            _posto.Finalizar(sucesso, error);
            _pollVersion++;
            ToggleAuto.IsEnabled = true;
            BtnSettings.IsEnabled = true;
            Render();
        }
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_logPath)) return;
        try { Clipboard.SetText(_logPath); }
        catch (Exception) { MessageBox.Show(this, "Não foi possível copiar o caminho do log.", "Área de transferência", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private void Window_Closing(object sender, CancelEventArgs e)
    {
        if (_demo != null || _posto.Estado != EstadoPosto.Limpando) return;
        e.Cancel = true;
        MessageBox.Show(this, "Aguarde o fim da limpeza", "Limpador USB", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void Render()
    {
        BtnSettings.IsEnabled = !_settingsOpen && _posto.Estado is not (EstadoPosto.Contagem or EstadoPosto.Limpando);
        ToggleAuto.IsEnabled = _demo == null && _posto.Estado is not (EstadoPosto.Contagem or EstadoPosto.Limpando);
        TxtMode.Text = _config.Modo == "clean_only" ? "Modo: só limpar" : $"Modo: formatar {_config.SistemaArquivos} '{_config.Rotulo}'";
        if (_demo != null)
        {
            _updatingToggle = true;
            ToggleAuto.IsChecked = _posto.Estado is EstadoPosto.Contagem or EstadoPosto.Limpando or EstadoPosto.Concluido;
            _updatingToggle = false;
        }
        TxtMode.ToolTip = TxtMode.Text;
        TxtLast.ToolTip = TxtLast.Text;
        TxtCount.Text = $"Limpos hoje: {_limposHoje}";
        BtnPrimary.Visibility = Visibility.Collapsed;
        BtnSecondary.Visibility = Visibility.Collapsed;
        BtnCopy.Visibility = Visibility.Collapsed;
        Progress.Visibility = Visibility.Collapsed;
        TxtExtra.Text = "";
        TxtExtra.ToolTip = null;
        BtnSecondary.Style = (Style)FindResource("DarkButton");
        StateCard.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(_posto.Estado switch
        {
            EstadoPosto.Aguardando => "#27313F", EstadoPosto.VariosDiscos => "#713044",
            EstadoPosto.Detectado => "#6B571E", EstadoPosto.Contagem => "#79431E",
            EstadoPosto.Limpando => "#173B67", EstadoPosto.Concluido => "#205A3C",
            EstadoPosto.Erro => "#713044", _ => "#374151"
        }));
        var d = _posto.Disco;
        var info = d == null ? "" : $"{d.FriendlyName} • {d.SizeGB:0.##} GB\nSérie: {(string.IsNullOrWhiteSpace(d.SerialNumber) ? "—" : d.SerialNumber.Trim())} • Letras: {d.DriveLetters}";
        switch (_posto.Estado)
        {
            case EstadoPosto.Aguardando:
                TxtMain.Text = "Aguardando HD" + new string('.', _dots);
                TxtDetail.Text = "Conecte um HD ou SSD no USB";
                break;
            case EstadoPosto.VariosDiscos:
                TxtMain.Text = "Mais de um disco USB conectado";
                TxtDetail.Text = "Deixe só o HD que vai limpar";
                break;
            case EstadoPosto.Detectado:
                TxtMain.Text = "HD detectado";
                TxtDetail.Text = info;
                if (d?.ElegivelAutomatico == false) TxtExtra.Text = d.MidiaRemovivel ?
                    "Pendrive: sempre pergunta antes de limpar" : "Tipo de disco não identificado: confirme antes de limpar";
                BtnPrimary.Content = "LIMPAR"; BtnPrimary.Visibility = Visibility.Visible;
                BtnSecondary.Content = "Não limpar"; BtnSecondary.Visibility = Visibility.Visible;
                break;
            case EstadoPosto.Contagem:
                TxtMain.Text = $"Limpando em {_posto.SegundosRestantes}…";
                TxtDetail.Text = info;
                BtnSecondary.Content = "CANCELAR"; BtnSecondary.Style = (Style)FindResource("CancelActionButton"); BtnSecondary.Visibility = Visibility.Visible;
                break;
            case EstadoPosto.Limpando:
                TxtMain.Text = "Limpando… não retire o HD";
                TxtDetail.Text = info;
                Progress.Visibility = Visibility.Visible;
                break;
            case EstadoPosto.Concluido:
                TxtMain.Text = "Limpo! Pode retirar o HD";
                TxtDetail.Text = info;
                break;
            case EstadoPosto.Erro:
                TxtMain.Text = "Falha ao limpar";
                TxtDetail.Text = _posto.Erro;
                TxtExtra.Text = string.IsNullOrWhiteSpace(_logPath) ? "" : $"Log: {System.IO.Path.GetFileName(_logPath)}";
                TxtExtra.ToolTip = _logPath;
                BtnPrimary.Content = "Tentar de novo"; BtnPrimary.Visibility = Visibility.Visible;
                BtnCopy.Visibility = Visibility.Visible;
                break;
            case EstadoPosto.Ignorado:
                TxtMain.Text = "HD não será limpo. Retire o HD";
                TxtDetail.Text = info;
                break;
        }
        if (!string.IsNullOrWhiteSpace(_falhaConsulta))
            TxtExtra.Text = string.IsNullOrWhiteSpace(TxtExtra.Text) ? _falhaConsulta : TxtExtra.Text + "\n" + _falhaConsulta;
        TxtExtra.Visibility = string.IsNullOrWhiteSpace(TxtExtra.Text) ? Visibility.Collapsed : Visibility.Visible;
    }
}
