# REVISAO-001 — Tela de posto (v3.0.0)

> Revisão estática do diff `colab/_diff_para_revisao.txt` frente ao `colab/PLANO-001-tela-de-posto.md`, `colab/RELATORIO-001-tela-de-posto.md` e `AGENTS.md`. Nenhum comando foi executado e nenhum arquivo de código foi alterado.

## Resumo executivo

**Veredito: `bloqueado`** — há **2 achados bloqueadores** ligados diretamente às prioridades de segurança de um aplicativo que apaga discos (pendrive/mídia desconhecida elegível ao automático e condição de corrida entre *poll* e execução podendo gerar laço de limpeza do mesmo disco), além de **9 achados importantes** (incluindo overflow/corte de UI em 720×520 e 640×480, `NullReferenceException` em `config.json` com `"Letra": null`, testes que não testam o que afirmam e perda da tela de erro de revalidação) e **7 achados menores**.

**Pontos positivos verificados:**
- Filtro de elegibilidade (`BusType == "USB"`, `!IsBoot`, `!IsSystem`, `!IsReadOnly`, `!IsOffline`) aplicado tanto no PowerShell quanto em C# (`DiskService.IsDiskEligible` e `PostoLimpeza`).
- Revalidação por exclusividade, número e identidade feita antes da desmontagem e novamente imediatamente antes do `diskpart`.
- Identidade por série aparada com fallback `FriendlyName|SizeBytes`, sanitização de caracteres de controle/aspas no rótulo e saída OEM do `diskpart` implementados corretamente.
- Remoção da tela antiga (`ConfirmWindow`, `DataGrid`, busca, tema) e atualização coerente da documentação (`README.md`, `AGENTS.md`, `CONTEXT.md`, `MEMORY.md`, `LEIA-ME.txt`, `ROADMAP.md`).

---

## Achados

### 1. Pendrive ou mídia desconhecida pode ser apagado no modo automático
- **Local:** `Models/UsbDisk.cs:22-23`
- **Gravidade:** `bloqueia`
- **Problema concreto:** `ElegivelAutomatico` usa uma *denylist* de igualdade exata apenas contra `"Removable Media"`:
  ```csharp
  public bool ElegivelAutomatico => !string.IsNullOrWhiteSpace(MediaType) &&
      !string.Equals(MediaType.Trim(), "Removable Media", StringComparison.OrdinalIgnoreCase);
  ```
  Na documentação oficial do WMI `Win32_DiskDrive.MediaType` da Microsoft, pendrives e mídias removíveis também são reportados como **`"Removable media other than floppy"`**, e mídias cujo tipo não pôde ser determinado são reportadas como **`"Format is unknown"`**. Como ambos os valores não são vazios e diferem de `"Removable Media"`, `ElegivelAutomatico` avalia para `true`.
- **Cenário de falha:** Com a limpeza automática ligada, o técnico conecta um pendrive USB (ou dispositivo com controlador genérico) cujo `Win32_DiskDrive.MediaType` vem como `"Removable media other than floppy"` ou `"Format is unknown"`. Em vez de pedir confirmação manual (regra 3.2 do plano e regra 5 do `AGENTS.md`), o posto entra em `Contagem` de 5 s e executa `diskpart clean` automaticamente.
- **Direção de correção:** Usar *allowlist* dos valores conhecidos de HD/SSD (`"Fixed hard disk media"`, `"External hard disk media"`) ou, no mínimo, rejeitar qualquer `MediaType` que contenha `"Removable"` ou `"Unknown"` (case-insensitive), cobrindo esses casos nos testes.

---

### 2. Condição de corrida entre `PollAsync()` em andamento e `ExecutarAsync()` pode causar laço de limpeza automática do mesmo disco
- **Local:** `MainWindow.xaml.cs:53-76`, `MainWindow.xaml.cs:141-192` e `Services/PostoLimpeza.cs:39-44`
- **Gravidade:** `bloqueia`
- **Problema concreto:** `PollAsync()` não possui token de cancelamento nem controle de geração/versão: ao retornar de `await DiskService.GetUsbDisksAsync()` (`MainWindow.xaml.cs:59`), verifica apenas `if (_settingsOpen) return;` (`MainWindow.xaml.cs:60`) e repassa um snapshot possivelmente obsoleto para `_posto.ReceberPoll(disks)`. Em paralelo, `PostoLimpeza.ReceberPoll` executa `_tratados.RemoveWhere(id => !presentes.Contains(id));` (`Services/PostoLimpeza.cs:43`) **antes** de verificar `if (Estado == EstadoPosto.Limpando) return;` (`Services/PostoLimpeza.cs:44`).
- **Cenário de falha:** Com limpeza automática ligada, um `PollAsync()` inicia durante o último segundo de `Contagem`. Enquanto esse processo PowerShell (`Get-Disk`) ainda executa, `Tique()` muda o estado para `Limpando` e dispara `ExecutarAsync()`, que desmonta volumes e executa `diskpart clean`. Durante essa operação, o `Get-Disk` concorrente do `PollAsync()` antigo pode enxergar o disco momentaneamente indisponível/offline e retornar `[]`. `ExecutarAsync()` termina rápido (`diskpart clean` em SSD leva ~0,5–1 s), chama `_posto.Finalizar(true)` (`Estado = Concluido`, adiciona a identidade em `_tratados`). Logo depois, o `PollAsync()` iniciado *antes* da limpeza conclui com `[]` e chama `_posto.ReceberPoll([])`, removendo a identidade de `_tratados` e voltando para `Aguardando`. No poll seguinte (2 s depois), o mesmo HD ainda conectado é detectado novamente, entra em `Contagem` de 5 s e é limpo em laço (violação da regra 10 do `AGENTS.md` e seção 2 do plano).
- **Direção de correção:** Incrementar um contador de geração (`_pollVersion`) ao iniciar e finalizar `ExecutarAsync()` (e em ações de transição explícita), descartando em `PollAsync()` qualquer retorno cuja geração não corresponda à atual; em `PostoLimpeza.ReceberPoll`, mover `if (Estado == EstadoPosto.Limpando) return;` para antes de alterar `_tratados`.

---

### 3. Erro de revalidação por troca de disco some em até 2 s e dispara contagem no novo disco
- **Local:** `Services/PostoLimpeza.cs:70-73`
- **Gravidade:** `importante`
- **Problema concreto:** No estado `Erro`, `ReceberPoll` só mantém o estado se `atual.Number == NumeroCapturado && atual.Identidade == IdentidadeCapturada`. Quando a falha ocorre exatamente porque o disco foi substituído por outro antes do `diskpart` (regra 3.4), a identidade do disco presente no poll seguinte é diferente da capturada.
- **Cenário de falha:** Com automático ligado, o HD A entra em `Limpando`, mas foi trocado pelo HD B antes da revalidação. `Revalidar` aborta corretamente e leva o posto para `Erro` com `"O disco mudou antes da limpeza; nada foi apagado"`. Menos de 2 s depois, o próximo poll encontra apenas o HD B; `ReceberPoll` não retorna na linha 72, sai de `Erro` sem o técnico conseguir ler a mensagem ou copiar o log, e já entra em `Contagem` de 5 s sobre o HD B.

---

### 4. Faixa de controle (`TxtMode` + interruptor) corta ou colide em 640×480 e 720×520 com rótulo de 32 caracteres
- **Local:** `MainWindow.xaml:48-54`
- **Gravidade:** `importante`
- **Problema concreto:** `TxtMode` (`DockPanel.Dock="Right"`) e o `StackPanel` (`ToggleAuto` + `"Limpeza automática"`) dividem a mesma linha dentro de um `DockPanel`, sem `Grid` com colunas, sem `Margin` entre eles e sem `TextTrimming="CharacterEllipsis"` ou `TextWrapping="Wrap"` em `TxtMode`. Por ser o primeiro filho do `DockPanel`, `TxtMode` reserva toda a largura que deseja à direita e comprime o último filho (`StackPanel` da esquerda).
- **Cenário de falha:** Em modo `"Limpar e formatar"` com `exFAT` e rótulo de 32 caracteres (`MainWindow.xaml.cs:210`), `TxtMode` exibe algo como `Modo: formatar exFAT 'BACKUP_FABRICA_LINHA_01_2026_SSD'` (~430–540 px em `FontSize="14"`). Somado aos ~196 px do interruptor + texto `"Limpeza automática"`, o total (626–736 px) excede a largura útil do `Grid` em 640×480 (~580 px) e pode exceder 720×520 (~660 px) com letras largas, cortando `"Limpeza automática"` (e encostando os textos sem margem).

---

### 5. Rodapé (`TxtLast` + `TxtCount`) corta `"Limpos hoje: N"` quando o modelo do disco é longo
- **Local:** `MainWindow.xaml:55-58`
- **Gravidade:** `importante`
- **Problema concreto:** `TxtLast` (`DockPanel.Dock="Right"`) vem antes de `TxtCount` na mesma linha de um `DockPanel`, sem `Margin` entre os dois elementos e sem `TextTrimming="CharacterEllipsis"` ou `TextWrapping="Wrap"`.
- **Cenário de falha:** Após limpar um disco com `FriendlyName` longo (ex.: `ASMT 2115 USB 3.0 to SATA Bridge SCSI Disk Device`), `TxtLast` exibe `"Último: ASMT 2115 USB 3.0 to SATA Bridge SCSI Disk Device às 14:35"` (~460–540 px). Na largura útil de 640×480 (~580 px), `TxtLast` toma prioridade no `DockPanel` e corta/esmaga `"Limpos hoje: N"` à esquerda (ou cola nele sem espaço).

---

### 6. Cartão central sem `ScrollViewer` e com `TxtExtra` sempre visível corta topo e botões em 640×480 (e em erros longos em 720×520)
- **Local:** `MainWindow.xaml:35-47` (especialmente linhas `36` e `39`)
- **Gravidade:** `importante`
- **Problema concreto:** O conteúdo do `StateCard` (`Padding="28"`) fica em um `StackPanel VerticalAlignment="Center"` sem `ScrollViewer`, com altura útil interna de apenas ~213 px em 640×480 (~253 px em 720×520). Além disso, `TxtExtra` (`MainWindow.xaml:39`) nunca recebe `Visibility="Collapsed"` quando vazio, consumindo ~29 px (`FontSize="14"` + `Margin="0,10,0,0"`) mesmo sem texto.
- **Cenário de falha:**
  1. Em `Erro`, com `"FAT32 não aceita disco maior que 32 GB; mude nas Configurações"` (2 linhas em `FontSize="17"`) + `_logPath` de `DiskpartService.SaveErrorLog` (~130–150 caracteres sem espaços por incluir timestamp + GUID de 32 hex, quebrando em 3–4 linhas) + `TxtMain` + `BtnPrimary` (`FontSize="20"`), o bloco chega a ~241–270 px, estourando os ~213 px de 640×480 (e podendo estourar ~253 px em 720×520 quando a mensagem de exceção tem 3+ linhas). Por estar centralizado verticalmente, o WPF corta tanto o título no topo quanto os botões **"Tentar de novo"** e **"Copiar caminho do log"** na base.
  2. Em `Detectado`, com pendrive de modelo longo + nº de série longo + múltiplas letras (`TxtDetail` em 3–4 linhas) + `"Pendrive: sempre pergunta antes de limpar"` em `TxtExtra`, o bloco atinge ~227–250 px, cortando topo e botões em 640×480.

---

### 7. Botão `CANCELAR` na contagem regressiva não é grande (desvio da seção 2 do plano)
- **Local:** `MainWindow.xaml:43` e `MainWindow.xaml.cs:245`
- **Gravidade:** `importante`
- **Problema concreto:** A seção 2 do plano exige `**CANCELAR** (grande)` no estado `Contagem` (equivalente a `**LIMPAR** (grande)`). Porém `Contagem` exibe `BtnSecondary` (`MainWindow.xaml:43`), que usa a fonte padrão (12 pt) e aparência discreta de `"Não limpar"`, sem `FontSize="20"` nem cor de destaque.
- **Cenário de falha:** Durante os 5 segundos antes de apagar um disco automaticamente, o botão de emergência **CANCELAR** aparece pequeno e discreto, reduzindo a visibilidade e a facilidade de clique rápido.

---

### 8. `config.json` com `"Letra": null` lança `NullReferenceException` não tratada na abertura
- **Local:** `Services/ConfigService.cs:21` e `Services/ConfigService.cs:40`
- **Gravidade:** `importante`
- **Problema concreto:** Em `Configuracao.Normalizar()`, a linha 21 testa `Letra != "Automática" && !(Letra.Length == 2 ...)`. Se `Letra` vier `null` do JSON, `Letra.Length` lança `NullReferenceException`. O bloco `catch` de `LerAsync()` (linha 40) só trata `IOException`, `JsonException` e `UnauthorizedAccessException`.
- **Cenário de falha:** Se `%LOCALAPPDATA%\Limpador_USB\config.json` contiver `{"Letra": null}`, o app falha no evento `Loaded` com diálogo de erro inesperado em vez de restaurar os padrões silenciosamente, violando a seção 5 do plano ("JSON ausente ou inválido → padrões, sem erro na tela").

---

### 9. Testes `JsonInvalidoVoltaAoPadraoESemAutomatico` e `AutomaticoDoJsonEIgnorado` não testam o que dizem
- **Local:** `tests/Limpador_USB.Tests/PostoTests.cs:80-105` (especialmente linhas `89` e `102`)
- **Gravidade:** `importante`
- **Problema concreto:** Ambos os testes fazem `Assert.False(new PostoLimpeza().Automatico);` em uma instância recém-criada de `PostoLimpeza`, totalmente desconectada do objeto `config` retornado por `ConfigService.LerAsync()`. Além disso, `JsonInvalidoVoltaAoPadraoESemAutomatico` só valida `config.Modo`, não validando os padrões de `SistemaArquivos`, `Rotulo` e `Letra`.
- **Cenário de falha:** Se uma regressão futura adicionar `public bool Automatico { get; set; }` em `Configuracao` e carregar `"Automatico": true` do `config.json`, o teste `AutomaticoDoJsonEIgnorado` continuará passando verde. O teste deveria comprovar que `Configuracao` não expõe/carrega/serializa `Automatico` (ex.: inspecionando o JSON salvo por `SalvarAsync` e/ou `typeof(Configuracao).GetProperty("Automatico") == null`) e checar todos os campos padrão no caso de JSON inválido.

---

### 10. Mensagem de erro de consulta de discos some em menos de 1 s
- **Local:** `MainWindow.xaml.cs:70-74`, `MainWindow.xaml.cs:36-40` e `MainWindow.xaml.cs:215`
- **Gravidade:** `importante`
- **Problema concreto:** O `catch` de `PollAsync()` escreve `"Falha ao consultar discos: ..."` diretamente em `TxtExtra.Text` (`MainWindow.xaml.cs:73`), mas `_secondTimer` dispara `Render()` a cada 1 s (`MainWindow.xaml.cs:39`), e `Render()` sobrescreve `TxtExtra.Text = ""` (`MainWindow.xaml.cs:215`).
- **Cenário de falha:** Quando `Get-Disk`/PowerShell falha ou dá timeout, a mensagem de erro aparece por frações de segundo e desaparece, impedindo o técnico de perceber que a detecção está com falha (além de `Render()` recriar `SolidColorBrush` a cada segundo mesmo fora de `Aguardando`/`Contagem`).

---

### 11. Reentrância em `Settings_Click` e timers ativos durante modais (`MessageBox` do automático e `SettingsWindow`)
- **Local:** `MainWindow.xaml.cs:95-120` e `MainWindow.xaml.cs:122-139`
- **Gravidade:** `importante`
- **Problema concreto:**
  - Em `Auto_Changed` (`MainWindow.xaml.cs:101`), `MessageBox.Show` executa um *message pump* aninhado sem pausar `_pollTimer`.
  - Em `Settings_Click` (`MainWindow.xaml.cs:124-128`), não há guarda `if (_settingsOpen) return;`, não se bloqueia `EstadoPosto.Contagem` nem se desabilita `BtnSettings` antes do `await Task.Run(DiskService.GetAvailableDriveLetters)`. Além disso, `_secondTimer` (`MainWindow.xaml.cs:36-40`) não checa `_settingsOpen`.
- **Cenário de falha:**
  - Duplo clique rápido em `⚙ Configurações` antes de `GetAvailableDriveLetters` retornar abre duas janelas `SettingsWindow`; fechar a primeira executa `finally { _settingsOpen = false; }` enquanto a segunda continua aberta.
  - Enquanto o aviso de confirmação do automático está na tela, um poll pode detectar um novo HD por baixo do modal e, ao clicar OK, `DefinirAutomatico(true)` inicia imediatamente a contagem de 5 s sobre um disco que o usuário não revisou.

---

### 12. `ForceDismountVolumesAsync` redireciona stdout/stderr sem ler os pipes e não captura exceções
- **Local:** `Services/DiskService.cs:27-43`
- **Gravidade:** `menor`
- **Problema concreto:** `ProcessStartInfo` define `RedirectStandardOutput = true` e `RedirectStandardError = true`, mas nunca lê os fluxos (risco de travamento por buffer cheio até o timeout de 5 s). Além disso, apesar do comentário `"Best effort"` (linha 29), não há `try/catch` envolvendo `Process.Start` nem `process.Kill()` (que lança `InvalidOperationException` se o processo encerrar entre o cancelamento do timeout e a chamada de `Kill`).
- **Cenário de falha:** Se o comando PowerShell de desmontagem gerar saída grande ou encerrar exatamente no limite de 5 s, `ForceDismountVolumesAsync` lança exceção e aborta toda a operação indo para `Erro` sem executar `diskpart`.

---

### 13. `Copy_Click` chama `Clipboard.SetText` sem `try/catch`
- **Local:** `MainWindow.xaml.cs:194-197`
- **Gravidade:** `menor`
- **Problema concreto:** `Clipboard.SetText(_logPath)` é chamado sem tratamento de erro (a proteção existente na v2 foi removida).
- **Cenário de falha:** Se outro programa (RDP, gerenciador de área de transferência, antivírus) estiver segurando o clipboard do Windows no momento do clique em `"Copiar caminho do log"`, o WPF lança `COMException (CLIPBRD_E_CANT_OPEN)` e abre o diálogo de crash global (`App.xaml.cs:19`).

---

### 14. `PostoLimpeza.ReceberPoll` não atualiza `Disco` em `Detectado` e perde `Disco` ao voltar de `VariosDiscos` para disco já tratado
- **Local:** `Services/PostoLimpeza.cs:74-80`
- **Gravidade:** `menor`
- **Problema concreto:**
  - Na linha 79 (`Estado == EstadoPosto.Detectado`), quando o mesmo disco segue conectado, `ReceberPoll` retorna sem atualizar `Disco = atual`. Assim, se as `DriveLetters` aparecerem após a montagem inicial, nunca são atualizadas na tela; e se `MediaType` deixar de ser elegível ao automático, `Disco.ElegivelAutomatico` fica com valor antigo (se o usuário ligar o automático, inicia contagem indevida até ser barrada no `Revalidar`).
  - Nas linhas 74-78 (`_tratados.Contains(atual.Identidade)`), ao voltar de `VariosDiscos` (onde `Disco` virou `null`) para um disco já concluído, o estado muda de `Concluido` para `Ignorado` com `Disco == null` (sem modelo/série no cartão).
- **Cenário de falha:** Técnico limpa HD A (`Concluido`), conecta HD B por engano (`VariosDiscos`) e retira HD B; a tela passa a mostrar `"HD não será limpo. Retire o HD"` sem os dados do disco, gerando dúvida se o HD A já foi limpo.

---

### 15. Mapeamento de `Win32_DiskDrive.Index` não ignora índice nulo
- **Local:** `Services/DiskService.cs:52`
- **Gravidade:** `menor`
- **Problema concreto:** `ForEach-Object { $media[[int]$_.Index] = $_.MediaType }` converte um eventual `$_.Index` nulo para `0`, sobrescrevendo `$media[0]`.
- **Cenário de falha:** Em máquina com driver virtual que exponha `Win32_DiskDrive` sem `Index`, a chave `0` da tabela `$media` recebe o `MediaType` da entrada inválida (risco mitigado porque o disco 0 normalmente é boot/sistema, mas evitável checando `if ($null -ne $_.Index)`).

---

### 16. Quebras de linha no modelo/série quebram contagem do CSV; teste do contador não cobre sucesso automático de hoje
- **Local:** `Services/HistoricoService.cs:18, 37-39` e `tests/Limpador_USB.Tests/PostoTests.cs:106-119`
- **Gravidade:** `menor`
- **Problema concreto:** `Campo(string valor)` escapa aspas mas preserva `\r`/`\n`. Como `ContarSucessosAsync` lê linha a linha com `ReadAllLinesAsync` e exige `StartsWith(prefixo)` e `EndsWith(";sucesso;...")` na mesma linha física, qualquer quebra de linha em `FriendlyName`/`SerialNumber` quebra a contagem. Além disso, `ContaApenasSucessosDeHoje` só inclui `automatico = false` para `DateTime.Today`, não exercitando `";sucesso;sim"` no dia atual.
- **Cenário de falha:** Dispositivo USB com quebra de linha na string WMI gera registro multilinha no CSV que não é somado ao contador `"Limpos hoje"` ao reabrir o aplicativo.

---

### 17. Inconsistência sobre desligar o interruptor na contagem e falta de estilo visual desabilitado no `SwitchStyle`
- **Local:** `MainWindow.xaml:11-24`, `MainWindow.xaml.cs:209` e `colab/RELATORIO-001-tela-de-posto.md:19, 21`
- **Gravidade:** `menor`
- **Problema concreto:** O relatório afirma em uma linha que desligar o automático durante a contagem volta ao manual, e duas linhas depois que o interruptor fica bloqueado durante a contagem (`MainWindow.xaml.cs:209` desabilita `ToggleAuto` em `Contagem`). Além disso, `SwitchStyle` não possui trigger para `IsEnabled="False"` (ex.: `Opacity="0.45"`).
- **Cenário de falha:** Durante `Contagem` e `Limpando`, o interruptor continua com aparência ativa/clicável mesmo estando bloqueado.

---

### 18. Altura mínima da janela `Configurações` (`MinHeight="340"`) muito justa para o conteúdo
- **Local:** `Views/SettingsWindow.xaml:4, 10-28`
- **Gravidade:** `menor`
- **Problema concreto:** O `StackPanel` (`Margin="24"`, título, dois `RadioButton`, `Grid` de `3 × 38 px` e barra de botões com `Height="32"` e `Margin="0,18,0,0"`) ocupa ~304 px, enquanto a área cliente interna em `MinHeight="340"` tem ~301 px.
- **Cenário de falha:** Ao redimensionar a janela de Configurações para o mínimo (ou em escala DPI > 100%), a borda inferior dos botões `Cancelar`/`Salvar` fica rente ou cortada.
