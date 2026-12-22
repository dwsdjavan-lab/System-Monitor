# System Monitor: guia de instalação e uso

Este guia explica o que é preciso para o System Monitor funcionar corretamente, o que depende de cada recurso e como resolver os problemas mais comuns.

## 1. Requisitos

| Item | Necessário para | Observação |
|---|---|---|
| Windows 10 ou 11 | Tudo | Os cantos arredondados e o tema escuro são aplicados só no Windows 11. No Windows 10 o programa funciona normalmente, sem esses detalhes visuais. |
| .NET Framework 4.x | Compilar o programa | Já vem instalado no Windows 10 e 11. |
| Permissão de administrador | Sensores, S.M.A.R.T., FPS | O programa pede administrador ao abrir (UAC). Sem ele, alguns sensores não aparecem. |
| Driver NVIDIA | Temperatura, uso e clocks da GPU NVIDIA | Qualquer driver NVIDIA recente já inclui a biblioteca necessária. |
| Driver AMD Radeon | Temperatura, uso e clocks da GPU AMD | Sem o driver, a GPU AMD aparece como "Driver AMD indisponível". |
| `PresentMon.exe` | Contagem de FPS no overlay de jogos | Não vem com o programa. Veja a seção 5. |

GPUs Intel integradas ainda não têm leitura de sensores. Nesse caso, o programa mostra as outras informações normalmente, mas não a temperatura da GPU.

## 2. Instalação e compilação

1. Coloque na mesma pasta: `Monitor.cs`, `compilar-System-Monitor.bat`, `app.manifest` e `logo-neon.ico`.
2. Dê dois cliques em `compilar-System-Monitor.bat`.
3. Se a compilação der certo, a janela mostra "Pronto: SystemMonitor.exe foi gerado" e o programa abre sozinho.
4. Se a mensagem for "DEU ERRO", tire um print da janela para investigar.

O programa é portátil: o `SystemMonitor.exe` pode ficar em qualquer pasta. A única exceção é a opção **Iniciar com o Windows** (seção 4): ela guarda o caminho do `.exe`. Se você mudar a pasta do programa, desligue e ligue essa opção de novo.

Antes de compilar de novo, feche o programa pelo botão direito na faixa, em **Sair**. O script avisa se o programa ainda estiver aberto.

## 3. Como usar

- **Faixa na barra de tarefas:** mostra CPU, RAM, GPU e placa-mãe. Você escolhe o que aparece em **Configurações**.
- **Clique na faixa:** abre o painel completo, com histórico térmico, sensores e discos.
- **Arrastar a faixa:** move a faixa para outro lugar.
- **Botão direito na faixa:** abre o menu de opções.
- **Duplo clique na faixa:** libera memória RAM (seção 6).
- **Ctrl+Alt+F8:** liga e desliga o modo HUD, que deixa o painel transparente e faz o mouse atravessar a janela.
- **Esc:** fecha o painel ou a janela aberta.
- **Informações do sistema:** mostra dados da CPU, placa-mãe, memória, GPU, Windows e discos. Use **Copiar relatório** para colar as informações em outro lugar.
- **Configurações:** escolhe o que aparece na faixa, a transparência, a posição inicial e a opção de iniciar com o Windows.
- **Idioma:** clique na bandeira no rodapé do painel para trocar entre português, inglês e espanhol.

## 4. Iniciar com o Windows

Em **Configurações** ou no menu da faixa, marque **Iniciar com o Windows (administrador)**. Como o programa precisa de administrador, o Windows mostra a confirmação do UAC uma única vez, para criar uma tarefa agendada. Depois disso, o programa abre sozinho a cada login, já com permissão de administrador.

Para desfazer, desmarque a mesma opção. Ela remove a tarefa.

## 5. Overlay em jogos e FPS

Quando um app entra em tela cheia, a faixa vira um pequeno painel no canto da tela. Você escolhe o canto em **Canto do overlay**. O overlay fica transparente ao mouse, então não atrapalha os cliques no jogo.

Para ver o FPS no overlay:

1. Baixe o `PresentMon.exe` **somente** pelo repositório oficial: `https://github.com/GameTechDev/PresentMon`.
2. Coloque o arquivo na mesma pasta do `SystemMonitor.exe`.
3. Mantenha o programa aberto como administrador.
4. Ative **Mostrar FPS no overlay** no menu da faixa.

O programa executa qualquer arquivo na pasta cujo nome comece com `PresentMon` e termine em `.exe`. Por isso, use sempre a versão oficial e não deixe outros arquivos com esse nome na pasta.

Se o FPS aparecer como "N/D", confira se o `PresentMon.exe` está na pasta e se o programa está como administrador.

Se o overlay não aparecer em um jogo, o jogo pode estar em "janela sem bordas", que nem sempre o Windows reconhece como tela cheia. Nesse caso, use o jogo em tela cheia de verdade.

## 6. Limpeza de memória RAM

Duplo clique na faixa ou **Limpar memória RAM agora** no menu faz a limpeza. Por padrão, ela também roda 10 segundos depois que o programa abre. Para desligar essa limpeza automática, desmarque **Limpar a RAM ao iniciar o programa** no menu.

A limpeza libera memória temporariamente: as páginas são movidas para uma lista de espera do Windows e voltam quando os programas precisam delas. Por isso, pode haver uma pequena lentidão logo depois. O Windows já gerencia a memória sozinho, então o ganho é pequeno.

## 7. Sensores: o que aparece em cada caso

- **Temperaturas da placa-mãe (ACPI):** dependem da placa-mãe e da BIOS. Algumas placas não expõem nenhum sensor. Sem administrador, a lista mostra "Nenhum sensor exposto (execute como Administrador)".
- **"Placa" na faixa:** mostra a primeira zona térmica da BIOS, que nem sempre é a placa-mãe.
- **Discos (S.M.A.R.T.):** atualizados a cada cerca de 15 segundos. Alguns discos USB ou NVMe não informam a temperatura.
- **Clocks e uso da GPU:** dependem do driver. Se o driver não responder, a mensagem correspondente aparece no lugar dos valores.

## 8. Solução de problemas

| Mensagem ou problema | O que fazer |
|---|---|
| "Driver AMD (atiadlxx.dll) indisponível." | Instale ou atualize o driver Radeon. |
| "Driver AMD não respondeu." | Reinicie o programa como administrador. Se continuar, atualize o driver. |
| GPU NVIDIA sem temperatura | Atualize o driver NVIDIA e confira se o programa está como administrador. |
| "Nenhum sensor exposto (execute como Administrador)" | Abra o programa como administrador. |
| "Nenhum sensor S.M.A.R.T. encontrado." | O disco pode não informar a temperatura por USB ou NVMe. Isso não é erro do programa. |
| "PresentMon.exe não encontrado ao lado do programa." | Coloque o arquivo na pasta do programa (seção 5). |
| "Compilador do .NET Framework 4 nao encontrado." | Instale ou repare o .NET Framework 4.x. |
| "O monitor esta aberto." | Feche o programa pelo botão direito na faixa, em Sair, e compile de novo. |
| A faixa sumiu da barra | Confira no menu da faixa se **Mostrar faixa na barra de tarefas** está marcado. Você também pode usar o menu do ícone na bandeja. |
| A faixa ficou no lugar errado | Clique com o botão direito e escolha **Recolocar faixa ao lado da bandeja**. |
| O programa não abre de novo depois de fechar | Ele usa uma única instância. Se ainda estiver rodando, feche-o pela bandeja, em Sair. |

## 9. Apoio ao projeto

Se o System Monitor ajuda no seu dia a dia, você pode apoiar o projeto pelo botão de coração no painel ou pelo menu da faixa. O apoio é opcional e não libera nenhum recurso extra.

## 10. Licença

O projeto usa a licença MIT.
