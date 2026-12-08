# RELATORIO-001 — Tela de posto

> Execução do PLANO-001-tela-de-posto.md.

## 1. Resultado

`concluido`. A v3.0.0 usa uma tela de posto para um disco USB por vez, com limpeza manual ou automática cancelável, configurações, histórico e testes. O pacote foi gerado em `dist/LIMPADOR_USB/` e copiado para `releases/Limpador_USB-v3.0.0.exe`. Nenhum commit foi feito.

## 2. Olhe primeiro (ordenado por risco)

1. `Services/DiskService.cs:45` — A consulta real usa `Get-Disk` e `Win32_DiskDrive.MediaType` por `Index`. Os testes usam dados falsos; confira em hardware de teste se cada adaptador informa a classificação esperada. Valor vazio ou falha na consulta força confirmação manual.
2. `MainWindow.xaml.cs:141` — O caminho destrutivo revalida identidade, número e exclusividade antes da desmontagem e novamente antes do `diskpart`. Revise a ordem dessas chamadas e o tratamento de falhas.
3. `Services/PostoLimpeza.cs:39` — Revise as transições quando o disco some, aparece outro, a mídia deixa de ser elegível ao automático e um disco já tratado permanece conectado.
4. `MainWindow.xaml.cs:95` — O aviso do automático aparece uma vez por sessão; a contagem reinicia em 5 segundos ao ligá-lo com HD já detectado. Configurações ficam bloqueadas durante a contagem.
5. `Services/HistoricoService.cs:20` — O CSV usa BOM, separador `;` e campos de texto entre aspas. Falha de gravação é avisada na tela.

## 3. Decisões que tomei sozinho

- Ligar o automático com um HD já detectado inicia a contagem; desligá-lo durante a contagem volta à confirmação manual.
- Se o `MediaType` ficar desconhecido durante a contagem, a tela volta a pedir o clique manual.
- Configurações e interruptor ficam bloqueados também durante a contagem, para impedir mudanças enquanto a execução automática se aproxima. A consulta periódica pausa enquanto a janela modal de configurações está aberta.
- Revalido também antes de desmontar volumes, pois a desmontagem já é uma ação sobre o disco.
- Removi caracteres de controle e aspas do rótulo antes de gerar o script do `diskpart`, e rejeito modo, sistema de arquivos e letra inválidos.
- Mantive o histórico como registro de tentativas: inclui falhas de FAT32 e de revalidação, mas não cancelamentos.

## 4. Verificação feita

- `dotnet build -c Release` — Compilação com êxito; 0 avisos, 0 erros.
- `dotnet test tests/Limpador_USB.Tests` — 18 aprovados, 0 falhas.
- `dotnet publish Limpador_USB.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o dist\` — concluído.
- `dist/LIMPADOR_USB/Limpador_USB.exe`, `dist/Limpador_USB.exe` e `releases/Limpador_USB-v3.0.0.exe` — SHA-256 idêntico: `4D1419C6D4CD99AB0BB51CD7F961005FD1B7166D96818BCE98E197EBD42F9765`. `dist/LIMPADOR_USB/LEIA-ME.txt` presente.
- `git diff --check` — sem erros.
- O app não foi aberto e nenhum comando PowerShell de inventário ou limpeza de unidades foi executado durante a validação.

## 5. Fora do escopo que notei

- A interface e os retornos reais de PowerShell, WMI e `diskpart` precisam de validação posterior em hardware de teste controlado. A instrução deste trabalho proíbe abrir o app e tocar em discos.

## Rodada 2 — correções do PLANO-001b

### Olhe primeiro

1. `Models/UsbDisk.cs` e `Services/PostoLimpeza.cs`: o automático aceita somente os dois tipos conhecidos de HD; identidade tratada exige dois polls consecutivos de ausência. Erro só sai por **Tentar de novo** ou dois polls sem disco.
2. `MainWindow.xaml.cs`: a geração descarta consultas iniciadas antes de uma limpeza ou modal; **Tentar de novo** consulta novamente antes de associar o clique ao disco presente. A revalidação antes da desmontagem e imediatamente antes do `diskpart` permanece obrigatória.
3. `Services/Demonstracao.cs`: fonte e executor falsos, ciclo de estados e estados fixos. Com `--demonstracao`, a janela não chama serviços de disco nem grava configuração ou histórico.
4. `MainWindow.xaml`, `App.xaml` e `Views/SettingsWindow.xaml`: revise em 640×480 e 720×520, especialmente erro longo, faixa de modo, rodapé e botões. O cartão tem rolagem; textos de faixa e rodapé têm reticências e dica com o texto completo.

### Decisões que tomei sozinho

- O cartão de erro mostra só o nome do arquivo de log e deixa o caminho completo na dica e no botão de cópia.
- **Tentar de novo** faz uma consulta nova antes de sair do erro. Se ela falhar, mantém o erro e mostra a falha da consulta.
- Na demonstração, os controles destrutivos não executam ação, e Configurações altera apenas a configuração em memória.
- A contagem da demonstração avança de 5 a 1 em intervalos de 600 ms; os demais estados permanecem por 3 s.

### Verificação da rodada

- `dotnet build -c Release`: 0 avisos, 0 erros.
- `dotnet test tests/Limpador_USB.Tests`: 31 aprovados, 0 falhas. Testes usam somente discos falsos.
- Publicação com os parâmetros de `build.bat` concluída. `dist/LIMPADOR_USB/Limpador_USB.exe` e `releases/Limpador_USB-v3.0.0.exe` têm SHA-256 `0BF54C4BAF45D3F04FE10210A95032B5EDB8982F85722621810FC250107FE6F9`; `LEIA-ME.txt` foi copiado.
- `git diff --check`: sem erros. Nenhum commit foi feito.
- A instância aberta para inspeção usou somente `--demonstracao=Erro` e foi encerrada. A captura visual automatizada não pôde ser feita porque o serviço de controle do Windows não conectou ao canal nativo. O layout foi revisado estaticamente; a conferência visual nas duas resoluções continua pendente.
