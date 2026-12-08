# AGENTS.md — Guia do Limpador USB

## Produto e estrutura

Versão 3.0.0, C#/.NET 9 WPF. Posto para tratar um único HD/SSD SATA via USB por vez. `MainWindow.xaml[.cs]` apresenta o estado; `Services/PostoLimpeza.cs` é a máquina de estados sem E/S; `DiskService.cs` consulta discos em segundo plano; `DiskpartService.cs` monta/executa comandos; `ConfigService.cs` e `HistoricoService.cs` persistem em `%LOCALAPPDATA%\Limpador_USB\`; `Views/SettingsWindow` edita configurações. Testes xUnit em `tests/Limpador_USB.Tests`. Protótipo Python em `OLD/`.

## Regras obrigatórias de segurança

1. Apenas `BusType == "USB"`; nunca mostrar ou processar discos `IsBoot`, `IsSystem`, `IsReadOnly` ou `IsOffline`.
2. Exatamente um disco elegível para limpar. Com dois ou mais, mostrar bloqueio.
3. Identidade = série aparada; se vazia, `FriendlyName|tamanho em bytes`. Capturar identidade e número na detecção.
4. Imediatamente antes do `diskpart`, consultar discos novamente; exigir exatamente um elegível, com mesma identidade e número. Se mudar, não executar.
5. Limpeza automática apenas para `Win32_DiskDrive.MediaType` igual a `Fixed hard disk media` ou `External hard disk media` (sem espaços nas pontas, sem diferenciar maiúsculas), casado pelo `Index`. Qualquer outro valor, falha ou valor vazio exige clique manual.
6. O automático começa desligado em toda abertura, não é salvo no JSON e exige aviso OK/Cancelar uma vez por sessão ao ligar. Contagem fixa de cinco segundos; permitir cancelar. Se o disco sumir ou outro aparecer, cancelar a contagem.
7. No modo manual, o clique explícito **LIMPAR** é a confirmação destrutiva. No automático, a confirmação do interruptor e a contagem cancelável substituem a antiga janela modal.
8. FAT32 não opera acima de 32 GB. Enquanto limpa, bloquear interruptor, configurações e fechamento da janela.
9. Falhas do `diskpart` gravam saída completa em `%TEMP%\Limpador_USB_logs\`.
10. Nunca limpar o mesmo disco automaticamente em laço enquanto continuar conectado. A identidade só deixa o conjunto de tratados após dois polls consecutivos sem ela; polls iniciados antes de uma limpeza são descartados ao retornar.
11. `--demonstracao` e `--demonstracao=<estado>` usam apenas dados e execução falsos: não consultam discos, não chamam PowerShell/diskpart e não persistem configuração ou histórico. Nunca abrir o app real para validar a tela.

## Manutenção

Métodos de consulta/E/S devem usar `Task.Run` ou `async/await`, sem bloquear WPF. Testes usam apenas dados falsos e nunca chamam PowerShell, diskpart ou abrem o app. Validar com `dotnet build -c Release` e `dotnet test tests/Limpador_USB.Tests`. Para publicar, usar `build.bat`; o pacote fica em `dist\LIMPADOR_USB\`. Ao criar versão compilada, copiar o EXE para `releases/Limpador_USB-vX.Y.Z.exe`. Atualizar `README.md`, `CONTEXT.md`, `MEMORY.md` e este guia quando o fluxo mudar.
