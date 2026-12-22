# System Monitor

Monitor de hardware para Windows, leve, com uma faixa na barra de tarefas. Escrito em C# (WinForms, .NET Framework 4.x).

*A lightweight Windows hardware monitor with a taskbar strip. Interface in Portuguese, English and Spanish.*

## Telas


![Faixa na barra de tarefas](faixa.png)

![Painel](painel.png)

![Informações do sistema](informacoes.png)

![Configurações](configuracoes.png)

## Recursos

- CPU, RAM, GPU e placa-mãe na barra de tarefas (você escolhe o que aparece)
- Painel com histórico térmico, sensores e discos (S.M.A.R.T.)
- Informações do sistema
- Limpeza de memória RAM
- Overlay em jogos de tela cheia, com FPS opcional
- Modo HUD transparente (Ctrl+Alt+F8)
- Idiomas: português, inglês e espanhol

Alguns sensores dependem do hardware, do driver e de executar como administrador.

## Como compilar

1. Baixe `Monitor.cs` e `iniciar-compilador-automatico.bat` na mesma pasta.
2. Execute o `.bat`.
3. O programa `SystemMonitor.exe` é gerado na pasta.

## Versão compilada pronta para uso
https://github.com/dwsdjavan-lab/System-Monitor/releases/tag/v1.7.1

## FPS (opcional)

A contagem de FPS usa o [PresentMon](https://github.com/GameTechDev/PresentMon), um projeto separado que não acompanha este repositório. Coloque `PresentMon.exe` ao lado do programa e execute como administrador.

## Apoie o projeto

- [GitHub Sponsors](https://github.com/sponsors/dwsdjavan-lab)

## Licença

[MIT](LICENSE) © 2026 dwsdjavan-lab
