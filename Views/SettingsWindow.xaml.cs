using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Limpador_USB.Services;

namespace Limpador_USB.Views;

public partial class SettingsWindow : Window
{
    public Configuracao Configuracao { get; private set; }
    public SettingsWindow(Configuracao atual, System.Collections.Generic.IEnumerable<string> letras)
    {
        InitializeComponent();
        Configuracao = atual;
        ComboLetter.ItemsSource = letras.ToList();
        RadioClean.IsChecked = atual.Modo == "clean_only";
        RadioFormat.IsChecked = atual.Modo == "format_quick";
        ComboFs.SelectedItem = ComboFs.Items.Cast<ComboBoxItem>().First(i => (string)i.Content == atual.SistemaArquivos);
        TxtLabel.Text = atual.Rotulo;
        ComboLetter.SelectedItem = ComboLetter.Items.Cast<string>().Contains(atual.Letra) ? atual.Letra : "Automática";
        AtualizarModo();
    }
    private void Modo_Changed(object sender, RoutedEventArgs e) => AtualizarModo();
    private void AtualizarModo()
    {
        if (FormatOptions != null && RadioFormat != null) FormatOptions.IsEnabled = RadioFormat.IsChecked == true;
    }
    private void Cancelar_Click(object sender, RoutedEventArgs e) => DialogResult = false;
    private void Salvar_Click(object sender, RoutedEventArgs e)
    {
        Configuracao = new Configuracao
        {
            Modo = RadioFormat.IsChecked == true ? "format_quick" : "clean_only",
            SistemaArquivos = (string)((ComboBoxItem)ComboFs.SelectedItem).Content,
            Rotulo = TxtLabel.Text,
            Letra = ComboLetter.SelectedItem?.ToString() ?? "Automática"
        };
        Configuracao.Normalizar();
        DialogResult = true;
    }
}
