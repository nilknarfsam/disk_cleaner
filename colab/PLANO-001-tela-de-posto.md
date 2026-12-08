# PLANO-001 — Tela de posto: um HD por vez, com limpeza automática opcional (v3.0.0)

> Para quem vai executar (Codex). Leia o `AGENTS.md` inteiro antes. Ao terminar, preencha
> `colab/RELATORIO-001-tela-de-posto.md` no modelo `colab/TEMPLATE-RELATORIO.md`.

## 1. Por que

Na fábrica, o técnico liga **um HD SATA por vez** num adaptador USB, limpa e tira. Só a limpeza
rápida (`diskpart clean`) é necessária: a placa só precisa enxergar o SATA sem o sistema antigo.
A tela de hoje (lista, seleção múltipla, busca, filtros) é pensada para vários discos e confunde.
A tela nova é um **posto**: abre, espera o HD, detecta, pergunta (ou limpa sozinho) e conta.

## 2. Fluxo (máquina de estados)

Estados, cada um com cor própria no cartão central (tema escuro, letra grande):

| Estado | Cor | Texto principal | Ações |
|---|---|---|---|
| `Aguardando` | cinza-azulado | "Aguardando HD…" + "Conecte um HD ou SSD no USB" + reticências animadas | — |
| `VariosDiscos` | vermelho | "Mais de um disco USB conectado" + "Deixe só o HD que vai limpar" | — |
| `Detectado` | amarelo | "HD detectado" + modelo, tamanho (GB), nº de série, letras | **LIMPAR** (grande), **Não limpar** |
| `Contagem` | laranja | "Limpando em 5…4…3…2…1" + modelo/série | **CANCELAR** (grande) |
| `Limpando` | azul | "Limpando… não retire o HD" + barra indeterminada | — |
| `Concluido` | verde | "Limpo! Pode retirar o HD" + modelo/série | — |
| `Erro` | vermelho | "Falha ao limpar" + motivo curto + caminho do log + botão "Copiar caminho do log" | "Tentar de novo" |
| `Ignorado` | cinza | "HD não será limpo. Retire o HD" | — |

Transições:
- Detecção por *polling* a cada **2 s** (reaproveitar `DiskService.GetUsbDisksAsync`, fora da thread da UI; nunca dois *polls* ao mesmo tempo).
- 0 discos elegíveis → `Aguardando`. 2 ou mais → `VariosDiscos` (de qualquer estado que não seja `Contagem`/`Limpando`; em `Contagem`, ver regra 3.4).
- 1 disco cuja identidade **não** está na lista de "já tratados" → `Detectado` (ou `Contagem`, se a limpeza automática estiver ligada **e** o disco for elegível ao automático, seção 3.2).
- `LIMPAR` em `Detectado` → `Limpando` (o clique é a confirmação; não abrir outra janela modal).
- `Contagem` chega a 0 → `Limpando`. `CANCELAR` → `Ignorado`.
- `Limpando` termina bem → `Concluido`; mal → `Erro`.
- `Concluido`, `Ignorado`: a identidade do disco entra em "já tratados"; quando o disco **some** do *poll*, volta para `Aguardando` e a identidade sai da lista. **Isto impede limpar o mesmo HD em laço** no modo automático.
- `Erro`: "Tentar de novo" volta a `Detectado` (nunca direto para `Contagem`). Se o disco sumir, volta para `Aguardando`.

## 3. Regras de segurança (obrigatórias; acrescentar ao `AGENTS.md`)

1. Continuam valendo **todas** as regras do `AGENTS.md` (só USB, nunca boot/sistema/somente leitura/offline, revalidação antes do diskpart, log em erro).
2. **Limpeza automática só para HD/SSD.** Elegível ao automático = `Win32_DiskDrive.MediaType` do disco (casar `Index` com o número do disco) **diferente** de `"Removable Media"`. Pendrive (mídia removível) **sempre pergunta**, mesmo com o automático ligado; mostrar a linha "Pendrive: sempre pergunta antes de limpar". Se a consulta do `MediaType` falhar, tratar como **não elegível**.
3. **Identidade do disco** = número de série (sem espaços nas pontas); se vier vazio, `FriendlyName|tamanho em bytes`. A identidade é guardada ao detectar.
4. **Revalidação por identidade:** imediatamente antes do diskpart, consultar de novo; deve haver **exatamente 1** disco elegível, com a **mesma identidade e o mesmo número de disco**. Senão, não executa e vai para `Erro` com "O disco mudou antes da limpeza; nada foi apagado". Durante a `Contagem`, se o disco sumir ou outro aparecer, cancelar a contagem (`Aguardando` ou `VariosDiscos`).
5. **O interruptor "Limpeza automática" começa DESLIGADO toda vez que o app abre** e **não é salvo** no `config.json`. Ao ligar, mostrar uma vez por sessão: "Com a limpeza automática, todo HD conectado será apagado após 5 s. Pendrives continuam perguntando." (OK/Cancelar; Cancelar volta o interruptor).
6. Contagem fixa de **5 s**, sem configuração.
7. Enquanto `Limpando`, o interruptor, as Configurações e o fechar da janela ficam bloqueados (ao tentar fechar: "Aguarde o fim da limpeza").

## 4. Tela

Janela única, ~720×520, mínimo 640×480, centralizada, tema escuro (fundo `#14181F`, cartão `#1E2430`, texto claro). Remover a tela antiga inteira (DataGrid, busca, filtros, seleção múltipla, botão de tema, `ConfirmWindow`).
- **Topo:** ícone + "Limpador USB" + versão; à direita, botão **⚙ Configurações**.
- **Centro:** o cartão de estado (seção 2), ocupando a maior parte.
- **Faixa de controle:** interruptor deslizante (ToggleButton com estilo de *switch*) "Limpeza automática" + texto do modo atual ("Modo: só limpar" ou "Modo: formatar NTFS 'FORMATADO'").
- **Rodapé:** "Limpos hoje: N" à esquerda; à direita, "Último: <modelo> às HH:mm".
- Som: `SystemSounds.Asterisk` em `Concluido`, `SystemSounds.Hand` em `Erro`.

## 5. Configurações (janela modal "Configurações")

Salvas em `%LOCALAPPDATA%\Limpador_USB\config.json` (criar a pasta). Padrões:
- Modo: **"Só limpar (rápido)"** (padrão) ou "Limpar e formatar".
- Se formatar: sistema de arquivos NTFS (padrão) / exFAT / FAT32; rótulo (padrão `FORMATADO`, máx. 32); letra (Automática / D:–Z: livres).
- FAT32 com disco > 32 GB: não executar, ir para `Erro` com "FAT32 não aceita disco maior que 32 GB; mude nas Configurações".
- JSON ausente ou inválido → padrões, sem erro na tela. Migrar nada do `Limpador_USB_theme.cfg` antigo (pode ignorá-lo).

## 6. Histórico e contador

- Cada operação (sucesso ou falha, não as canceladas) acrescenta uma linha em `%LOCALAPPDATA%\Limpador_USB\historico.csv` (UTF-8 com BOM, `;`): `data;hora;modelo;serie;tamanho_gb;modo;resultado;automatico`. Cabeçalho na criação.
- "Limpos hoje" = linhas de sucesso com a data de hoje (lido ao abrir; incrementado em memória depois).
- Logs de erro do diskpart continuam em `%TEMP%\Limpador_USB_logs\`.
- Ler a saída do diskpart com a página de código OEM (registrar `CodePagesEncodingProvider` e usar `CultureInfo.CurrentCulture.TextInfo.OEMCodePage`), para os acentos saírem certos no log.

## 7. Código

- Lógica fora da janela, testável: `Services/PostoLimpeza.cs` (máquina de estados pura: recebe "resultado do *poll*", "clique", "tique de 1 s", "fim do diskpart" e devolve o novo estado; **sem** `Task.Delay`, timer ou WPF dentro), `Services/ConfigService.cs`, `Services/HistoricoService.cs`. A janela só liga timers e eventos a ela.
- `UsbDisk` ganha `MediaType` e `Identidade`. Tirar o que só servia à tela antiga (`IsSelected`, `DiskIcon` etc.) se não for mais usado.
- Projeto de testes novo `tests/Limpador_USB.Tests` (xUnit, `net9.0-windows`) referenciando o app; no `Limpador_USB.csproj` acrescentar `<Compile Remove="tests\**" />` (e o mesmo para `colab`/`OLD` se necessário) para o app não compilar os testes.
- Testes mínimos (todos com dados falsos, **nenhum** toca disco nem chama diskpart/PowerShell):
  - 1 disco novo → `Detectado`; com automático e HD → `Contagem`; com automático e pendrive → `Detectado`.
  - 2 discos → `VariosDiscos`; contagem cancela quando aparece um segundo disco ou o disco some.
  - `Concluido` não volta a `Detectado`/`Contagem` com o mesmo disco ainda conectado; volta a `Aguardando` quando ele some; um disco **diferente** conectado depois é detectado.
  - Revalidação: identidade diferente ou número diferente → não executa.
  - Identidade com série vazia usa nome|tamanho.
  - `config.json` inválido → padrões; o automático nunca vem do arquivo.
  - Contador: lê só sucessos de hoje do CSV.
  - `BuildDiskpartCommands` continua gerando `select disk N` + `clean` no modo só limpar.
- Versão **3.0.0** no `.csproj` (AssemblyVersion/FileVersion) e no título.

## 8. Documentação no mesmo trabalho

`README.md` (recursos e versão 3.0.0, sem prometer o que saiu), `AGENTS.md` (estrutura nova, regras 3.2–3.7, testes), `MEMORY.md` (entrada da 3.0.0), `CONTEXT.md` se citar a tela antiga, `LEIA-ME.txt` (uso pelo técnico, curto, no fluxo novo), `ROADMAP.md` (itens que deixaram de fazer sentido com a tela nova: marcar ou remover com uma linha de motivo).

## 9. Critério de aceite

- `dotnet build -c Release` sem avisos novos; `dotnet test tests/Limpador_USB.Tests` verde.
- `build.bat` (sem o `pause` interativo travar: rode o `dotnet publish` dele direto) gera `dist\LIMPADOR_USB\` com exe e LEIA-ME.
- Nada executa diskpart, PowerShell de disco ou abre a janela durante os testes.
- **Não** commitar. **Não** rodar o app como administrador nem conectar/limpar disco nenhum.
- Relatório em `colab/RELATORIO-001-tela-de-posto.md`.
