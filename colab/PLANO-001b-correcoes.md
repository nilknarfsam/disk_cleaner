# PLANO-001b — Correções da revisão da tela de posto + modo de demonstração

> Para o Codex. Corrige a v3.0.0 que você escreveu (PLANO-001) a partir de `colab/REVISAO-001-tela-de-posto.md`
> (leia inteira) e acrescenta o modo de demonstração. Ao terminar, acrescente a seção "Rodada 2" ao
> `colab/RELATORIO-001-tela-de-posto.md`, com "olhe primeiro" e "decisões que tomei sozinho".

## 1. Segurança (bloqueiam)

1. **Automático só por lista do que pode** (achado 1): `ElegivelAutomatico` = `MediaType` (sem espaços nas pontas, sem diferenciar maiúsculas) igual a `"Fixed hard disk media"` ou `"External hard disk media"`. Qualquer outro valor, inclusive vazio, `"Removable Media"`, `"Removable media other than floppy"` e `"Format is unknown"`, **pergunta**. Testes com cada um desses valores.
2. **Não esquecer o disco por um poll vazio** (achado 2): a identidade só sai de "já tratados" depois de **2 polls seguidos** sem ela. Em `ReceberPoll`, `if (Estado == Limpando) return;` vem **antes** de mexer em "já tratados". Na janela, um contador de geração: um poll iniciado antes de uma limpeza começar ou terminar é descartado ao voltar. Testes: (a) `Concluido` + 1 poll vazio + poll com o mesmo disco → continua sem limpar (não vai a `Contagem`); (b) 2 polls vazios seguidos → `Aguardando`, e o disco voltando depois é detectado de novo.
3. **Erro não some sozinho** (achado 3): em `Erro`, a tela só sai por "Tentar de novo" ou quando **não houver nenhum disco** (0 elegíveis por 2 polls seguidos). "Tentar de novo" com outro disco conectado trata esse disco como detecção nova, **sempre em `Detectado`** (manual). Teste.
4. **Modais pausam a detecção** (achado 11): enquanto o aviso do automático ou as Configurações estiverem abertos, nada de poll nem de tique; guarda contra reentrância em `Settings_Click` (desabilitar o botão antes do primeiro `await`). Depois de fechar o aviso com OK, se houver HD em `Detectado`, a contagem começa do 5 (o técnico vê o disco no cartão durante a contagem).
5. `Detectado` com o mesmo disco atualiza `Disco` a cada poll (letras e `MediaType`), achado 14; voltar de `VariosDiscos` para um disco já tratado mantém os dados do disco no cartão.

## 2. Robustez

- Achado 8: `Normalizar()` trata `null` em todos os campos; `LerAsync` volta aos padrões em **qualquer** exceção de leitura/parse. Teste com `{"Letra": null}` e `{"Modo": null}`.
- Achado 9: reescrever os dois testes: JSON inválido confere os 4 padrões; o automático não existe em `Configuracao` (`typeof(Configuracao).GetProperty("Automatico") == null`) e o JSON salvo não contém "Automatico".
- Achado 10: falha de consulta fica num campo do estado da janela (ex.: `_falhaConsulta`) mostrado pelo `Render` até o próximo poll bom.
- Achado 12: `ForceDismountVolumesAsync` não redireciona saída (ou lê os pipes), tudo em `try/catch`, `Kill` protegido.
- Achado 13: `Clipboard.SetText` em `try/catch`, com aviso curto se falhar.
- Achado 15: ignorar `Index` nulo.
- Achado 16: `Campo()` troca `\r`/`\n`/`;` por espaço; teste com sucesso automático de hoje.

## 3. Tela (nada pode cortar, sobrepor ou sair da janela em 720×520 nem em 640×480)

- **Faixa de controle e rodapé** (achados 4 e 5): `Grid` de 2 colunas (`*` e `Auto` não serve para texto longo: use `*`/`*` ou `Auto`/`*` com o texto longo na coluna `*`), margem entre as colunas, `TextTrimming="CharacterEllipsis"` e `ToolTip` com o texto completo em `TxtMode` e `TxtLast`. O modo mostra no máximo o rótulo cortado; nunca empurra o interruptor.
- **Cartão** (achado 6): `TxtExtra` some (`Collapsed`) quando vazio; o conteúdo do cartão fica num `ScrollViewer` com `VerticalScrollBarVisibility="Auto"`; o caminho do log usa `TextWrapping="Wrap"` com fonte menor (12) **ou** mostra só o nome do arquivo com o caminho completo no `ToolTip` (o botão continua copiando o completo). Diminuir o `Padding` do cartão em janela pequena se necessário (ex.: 20).
- **Botões grandes** (achado 7): `LIMPAR`, `CANCELAR` e `Tentar de novo` com fonte 20, altura mínima 48, cores próprias (LIMPAR amarelo-escuro, CANCELAR vermelho, texto legível); "Não limpar" e "Copiar caminho do log" secundários. Todos com o mesmo estilo escuro (sem o botão cinza-claro padrão do Windows), inclusive **⚙ Configurações** e os botões da janela de Configurações; estado de foco e desabilitado visíveis.
- **Cabeçalho:** trocar o emoji 💽 pelo `app.ico` (Image 28×28).
- **Interruptor desabilitado** (achado 17): opacidade 0.45.
- **Texto do pendrive:** "Pendrive: sempre pergunta antes de limpar" só quando o `MediaType` indicar removível; para tipo desconhecido, "Tipo de disco não identificado: confirme antes de limpar".
- **Configurações** (achado 18): `SizeToContent="Height"` ou `MinHeight` que caiba com folga; conteúdo em `ScrollViewer`.

## 4. Modo de demonstração (para conferir a tela sem hardware)

- Argumento `--demonstracao`: abre a janela normal, **sem** chamar `DiskService`, `DiskpartService`, PowerShell ou diskpart, sem gravar histórico nem config; título com " — DEMONSTRAÇÃO" e uma faixa no topo "DEMONSTRAÇÃO — nenhum disco é tocado".
- Argumento `--demonstracao=<estado>` (ex.: `--demonstracao=Erro`) congela a tela naquele estado com dados falsos **longos** (o pior caso), para captura: modelo `"ASMT 2115 USB 3.0 to SATA Bridge SCSI Disk Device"`, série `"WD-WXK1A2B3C4D5E6F7G8"`, letras `"E:, F:, G:"`, 931,51 GB; modo "formatar exFAT 'BACKUP_FABRICA_LINHA_01_2026_SSD'"; "Limpos hoje: 128"; "Último: ASMT 2115 USB 3.0 to SATA Bridge SCSI Disk Device às 14:35"; no `Erro`, a mensagem do FAT32 e um caminho de log real de tamanho típico (`%TEMP%\Limpador_USB_logs\diskpart_20261208_143512_<guid 32 hex>.log`). Estados aceitos: os 8 da máquina de estados, mais `DetectadoPendrive` e `Configuracoes` (abre a janela de Configurações sobre a principal).
- `--demonstracao` sem estado: percorre sozinho, 3 s por estado, Aguardando → Detectado → Contagem (5…1) → Limpando → Concluido → VariosDiscos → Erro → Ignorado, em laço.
- A demonstração passa pela mesma `PostoLimpeza` e pelo mesmo `Render`; o código dela fica separado (ex.: `Services/Demonstracao.cs`) e nunca é usado sem o argumento. Teste: com o argumento de demonstração, a fonte de discos é a falsa (injetar `Func<Task<List<UsbDisk>>>` e o executor de limpeza por interface/delegate na janela).

## 5. Aceite

- `dotnet build -c Release` sem avisos; `dotnet test tests/Limpador_USB.Tests` verde (com os testes novos acima).
- Publicar com o comando do `build.bat` e gerar `dist\LIMPADOR_USB\`.
- **Não** commitar; **não** rodar o app sem `--demonstracao`; não tocar em disco. Pode rodar o exe com `--demonstracao=<estado>` para conferir.
- Atualizar `AGENTS.md` (regras novas: lista do automático, 2 polls, demonstração) e `MEMORY.md`.
