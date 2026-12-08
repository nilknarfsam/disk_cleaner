# Limpador USB 3.0.0

Aplicativo Windows 10/11 em C#/.NET 9 WPF para limpar um HD ou SSD SATA por vez, conectado por adaptador USB. O modo padrão executa `diskpart clean` e deixa o disco não alocado. Também é possível configurar formatação rápida em NTFS, exFAT ou FAT32.

## Uso no posto

1. Abra o aplicativo como administrador e conecte somente o disco a tratar.
2. Confira modelo, capacidade, série e letras. Clique **LIMPAR** ou **Não limpar**.
3. Aguarde **Limpo! Pode retirar o HD** antes de trocar o disco.

O interruptor **Limpeza automática** inicia desligado a cada abertura. Ao ligá-lo, uma confirmação explica que HDs e SSDs serão apagados após uma contagem de 5 segundos. **CANCELAR** interrompe essa contagem. O automático só aceita os tipos `Fixed hard disk media` e `External hard disk media`; qualquer outro tipo pede clique em **LIMPAR**.

Configurações ficam em `%LOCALAPPDATA%\Limpador_USB\config.json`; o histórico CSV fica na mesma pasta. Logs de falha ficam em `%TEMP%\Limpador_USB_logs\`.

## Proteções

Só unidades USB elegíveis aparecem: discos de boot, sistema, offline e somente leitura são bloqueados. Havendo mais de um disco elegível, a limpeza é impedida. Antes de chamar `diskpart`, o app consulta de novo e exige o mesmo número e identidade de disco. FAT32 é bloqueado acima de 32 GB. Uma operação em andamento bloqueia configurações, interruptor e fechamento da janela.

Um disco já tratado só volta a ser oferecido após duas consultas consecutivas sem ele. Erros permanecem na tela até **Tentar de novo** ou duas consultas sem disco.

**A limpeza apaga dados de forma irreversível.** Confira o disco antes do clique ou da ativação do automático.

## Desenvolvimento

```powershell
dotnet build -c Release
dotnet test tests/Limpador_USB.Tests
.\build.bat
```

O pacote para o técnico fica em `dist\LIMPADOR_USB\`, com executável e `LEIA-ME.txt`. Os testes usam discos falsos e não invocam PowerShell nem diskpart.

Para conferir a tela sem hardware, use `--demonstracao` (ciclo de estados) ou `--demonstracao=Erro` (estado fixo). Também são aceitos os oito estados da máquina, `DetectadoPendrive` e `Configuracoes`. A demonstração não consulta discos nem grava configuração ou histórico.
