# Proteus v0.7 — estado da integração

A aplicação deve mostrar medições reais ou indicar que não há dados. Nunca substituir um pedido físico por uma simulação. Os testes automáticos podem usar respostas sintéticas isoladas. A presença de uma página, de uma gravação em flash ou de um botão não prova que o motor está a ser controlado.

| Área | O que o código confirma | Limite |
|---|---|---|
| Live Data | RPM, sincronização, entradas calibradas e telemetria por USB | Sem amostra válida, mostrar —. Um zero medido continua válido. |
| Logger | Histórico das amostras recebidas e leitura de ficheiros | A reprodução de ficheiros não é telemetria atual. |
| Engine Settings, sensores, VE, Lambda e ignição | Leitura e gravação com confirmação na ECU para os campos suportados | Persistência não comprova atuação. |
| Output Config e Output Modes | Transporte e armazenamento | A sequência de bancada usa a pinagem física predefinida, sem remapeamento. |
| Diagnostics / Check outputs | Observação de 24 pinos do MCU | Sem medição elétrica no J102 ou deteção de cargas. |
| Diagnostics / Injection and ignition output test | TNFXARM1 e TNFXONE1, uma passagem, por ordem física ou de disparo | Só bancada isolada sem cargas. Falta validação no conector. |
| Injeção e ignição contínuas | O agendador normal mantém eventos em memória | Não comanda os atuadores. Não usar para conduzir um motor. |
| AutoTune | Lê estado e bloqueia se faltar confirmação do ciclo aplicado | Depende do controlo real do motor. |
| Resistência de injetores, corte temporário de cilindros e teste de arranque | Botões indisponíveis | Falta suporte físico no firmware. |
| Outras páginas marcadas como locais | Edição no PC | Não assumir execução na ECU. |

Revisão estática parcial, firmware 0.1.58. Cada integração adicional deve distinguir configuração local, confirmação pela ECU e medição física. Verificar falhas de ligação e impedir repetição automática de comandos físicos sem confirmação.
