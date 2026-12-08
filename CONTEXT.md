# CONTEXT.md — Contexto do produto

## Objetivo

Posto de fábrica para tratar um HD SATA por vez, conectado via adaptador USB. A operação padrão é `diskpart clean`, deixando o disco não alocado para a placa reconhecê-lo sem o sistema anterior.

## Fluxo

A janela aguarda um disco USB elegível. Com um único disco, mostra modelo, capacidade, série e letras e oferece **LIMPAR** ou **Não limpar**. Com dois ou mais, bloqueia a ação. Opcionalmente, o técnico liga a limpeza automática, confirma o aviso da sessão e tem 5 segundos para cancelar. Apenas `Fixed hard disk media` e `External hard disk media` entram no automático; demais tipos continuam em confirmação manual. O mesmo disco só é liberado após dois polls consecutivos sem sua identidade. Erros persistem até tentativa manual ou dois polls vazios.

Modais suspendem detecção e contagem. O modo `--demonstracao` percorre estados falsos, e `--demonstracao=<estado>` congela um estado para inspeção, sem acesso a discos ou persistência.

## Configuração e registro

O modo padrão só limpa. A janela de configurações permite formatar rapidamente em NTFS, exFAT ou FAT32, com rótulo e letra. O modo é persistido em `%LOCALAPPDATA%\Limpador_USB\config.json`; o automático não é persistido. Sucessos e falhas entram em `historico.csv`, e a tela mostra sucessos do dia. Falhas de `diskpart` registram a saída em `%TEMP%\Limpador_USB_logs\`.
