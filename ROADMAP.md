# ROADMAP — Limpador USB

## Entregue na v3.0.0

- [x] Tela de posto para um disco por vez, com contagem automática opcional e confirmação manual de pendrives.
- [x] Configuração persistente de limpeza ou formatação, histórico CSV e contador diário.
- [x] Revalidação por identidade e número antes do diskpart.

## Itens antigos encerrados pela mudança de fluxo

- Alternador de tema e persistência de tema: a tela de posto usa tema escuro fixo para manter o estado legível.
- Pesquisa, seleção em lote, indicadores de ocupação e ejeção: não servem ao processo de um HD por vez.
- Rótulos sugeridos e alternador multilíngue: fora do fluxo simples do posto.
- Benchmark de escrita, `clean all` e telemetria SMART: fora do objetivo de limpeza rápida e poderiam prolongar ou alterar a operação.

## Próximo cuidado

- Validar visualmente a tela e o comportamento com hardware de teste em ambiente controlado antes de uso em produção.
