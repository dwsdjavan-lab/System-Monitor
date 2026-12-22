// =====================================================================
//  System Monitor  -  painel moderno + faixa discreta na barra de tarefas
//
//  Compilar (prompt de comando):
//    C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /target:winexe /out:SystemMonitor.exe ^
//        /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Management.dll Monitor.cs
//
//  Atalho global:  Ctrl + Alt + F8  ->  liga/desliga o modo HUD (transparente, o mouse passa direto)
//
//  Autor: dwsdjavan-lab
//  Licença: MIT © 2026 dwsdjavan-lab
// =====================================================================
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

// nome mostrado pelo Windows (Gerenciador de Tarefas, propriedades do arquivo)
[assembly: System.Reflection.AssemblyTitle("System Monitor")]
[assembly: System.Reflection.AssemblyProduct("System Monitor")]
[assembly: System.Reflection.AssemblyCompany("dwsdjavan-lab")]
[assembly: System.Reflection.AssemblyCopyright("MIT © 2026 dwsdjavan-lab")]
[assembly: System.Reflection.AssemblyVersion("1.7.0.0")]

namespace MeuMonitorNativo
{
    // ------------------------------------------------------------------
    //  Chamadas nativas do Windows
    // ------------------------------------------------------------------
    internal static class Nativo
    {
        public const int WS_EX_NOACTIVATE = 0x08000000;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_TRANSPARENT = 0x00000020;
        public const int GWL_EXSTYLE = -20;
        public const int WM_NCLBUTTONDOWN = 0xA1;
        public const int HTCAPTION = 2;
        public const int WM_HOTKEY = 0x0312;
        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOACTIVATE = 0x0010;
        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        public struct MEMORYSTATUSEX
        {
            public uint dwLength; public uint dwMemoryLoad;
            public ulong ullTotalPhys; public ulong ullAvailPhys;
            public ulong ullTotalPageFile; public ulong ullAvailPageFile;
            public ulong ullTotalVirtual; public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("user32.dll")] public static extern bool ReleaseCapture();
        [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string lpClassName, string lpWindowName);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT r);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr hIcon);
        [DllImport("shell32.dll")] public static extern int SHQueryUserNotificationState(out int state);
        [DllImport("kernel32.dll")] public static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);
        [DllImport("kernel32.dll")] public static extern IntPtr OpenProcess(uint acesso, bool herdar, int pid);
        [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll")] public static extern bool IsProcessorFeaturePresent(uint recurso);
        [DllImport("psapi.dll")] public static extern bool EmptyWorkingSet(IntPtr hProcess);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

        // PROCESS_SET_QUOTA | PROCESS_QUERY_INFORMATION
        public const uint PROCESS_RAM = 0x0500;

        public static int PidPrimeiroPlano()
        {
            try
            {
                uint pid;
                GetWindowThreadProcessId(GetForegroundWindow(), out pid);
                return (int)pid;
            }
            catch { return 0; }
        }

        public static double RamLivreMB()
        {
            try
            {
                MEMORYSTATUSEX m = new MEMORYSTATUSEX();
                m.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
                if (GlobalMemoryStatusEx(ref m)) return m.ullAvailPhys / 1048576.0;
            }
            catch { }
            return 0;
        }

        // Tema escuro + cantos arredondados + borda fina (Windows 11). No Windows 10 devolve false.
        public static bool EstiloModerno(IntPtr hwnd, Color borda)
        {
            try
            {
                int escuro = 1;
                DwmSetWindowAttribute(hwnd, 20, ref escuro, 4);
                int canto = 2;
                bool ok = DwmSetWindowAttribute(hwnd, 33, ref canto, 4) == 0;
                if (ok)
                {
                    int cor = borda.R | (borda.G << 8) | (borda.B << 16);
                    DwmSetWindowAttribute(hwnd, 34, ref cor, 4);
                }
                return ok;
            }
            catch { return false; }
        }
    }

    // ------------------------------------------------------------------
    //  Idiomas: o texto em português é a chave; 0 = português, 1 = inglês, 2 = espanhol
    // ------------------------------------------------------------------
    internal static class I18n
    {
        public static int Idioma = 0;

        private static readonly string[,] tabela = new string[,]
        {
            { "Carregando...", "Loading...", "Cargando..." },
            { "Detectando GPU...", "Detecting GPU...", "Detectando GPU..." },
            { "Processador", "Processor", "Procesador" },
            { "Driver AMD não respondeu.", "AMD driver did not respond.", "El controlador AMD no respondió." },
            { "Driver AMD (atiadlxx.dll) indisponível.", "AMD driver (atiadlxx.dll) unavailable.", "Controlador AMD (atiadlxx.dll) no disponible." },
            { "Leitura S.M.A.R.T. indisponível.", "S.M.A.R.T. reading unavailable.", "Lectura S.M.A.R.T. no disponible." },
            { "Sensor", "Sensor", "Sensor" },
            { "Zona ", "Zone ", "Zona " },
            { "Erro ao ler sensores da GPU.", "Error reading GPU sensors.", "Error al leer los sensores de la GPU." },
            { "Disco", "Disk", "Disco" },
            { "Disco ", "Disk ", "Disco " },
            { "Nenhum sensor S.M.A.R.T. encontrado.", "No S.M.A.R.T. sensor found.", "No se encontró ningún sensor S.M.A.R.T." },
            { "PresentMon.exe não encontrado ao lado do programa.", "PresentMon.exe not found next to the program.", "No se encontró PresentMon.exe junto al programa." },
            { "Apoie o projeto", "Support the project", "Apoya el proyecto" },
            { "Livre", "Any", "Libre" },
            { "Cripto (USDC / USDT)", "Crypto (USDC / USDT)", "Cripto (USDC / USDT)" },
            { "Copiar chave Pix", "Copy Pix key", "Copiar clave Pix" },
            { "Copiar Pix Copia e Cola", "Copy Pix code", "Copiar código Pix" },
            { "Abrir página de apoio", "Open support page", "Abrir página de apoyo" },
            { "Cripto", "Crypto", "Cripto" },
            { "Abrir GitHub Sponsors", "Open GitHub Sponsors", "Abrir GitHub Sponsors" },
            { "Copiar link", "Copy link", "Copiar enlace" },
            { "Link copiado!", "Link copied!", "¡Enlace copiado!" },
            { "APOIO PELO GITHUB", "SUPPORT VIA GITHUB", "APOYO POR GITHUB" },
            { "Cartão internacional", "International card", "Tarjeta internacional" },
            { "PÁGINA DE APOIO", "SUPPORT PAGE", "PÁGINA DE APOYO" },
            { "Copiar endereço (", "Copy address (", "Copiar dirección (" },
            { "Ver na PolygonScan", "View on PolygonScan", "Ver en PolygonScan" },
            { "Não foi possível copiar. Tente novamente.", "Could not copy. Try again.", "No se pudo copiar. Inténtalo de nuevo." },
            { "Endereço copiado! Use a rede ", "Address copied! Use the network ", "¡Dirección copiada! Usa la red " },
            { " e envie USDC ou USDT.", " and send USDC or USDT.", " y envía USDC o USDT." },
            { "Defina a chave Pix na classe Doacao e recompile.", "Set the Pix key in the Doacao class and rebuild.", "Define la clave Pix en la clase Doacao y recompila." },
            { "Chave Pix copiada! Cole no app do seu banco.", "Pix key copied! Paste it in your bank app.", "¡Clave Pix copiada! Pégala en la app de tu banco." },
            { "Pix Copia e Cola de R$ ", "Pix code of R$ ", "Código Pix de R$ " },
            { " copiado!", " copied!", " ¡copiado!" },
            { "Pix Copia e Cola copiado! Escolha o valor no seu banco.", "Pix code copied! Choose the amount in your bank.", "¡Código Pix copiado! Elige el importe en tu banco." },
            { "Não foi possível abrir o link.", "Could not open the link.", "No se pudo abrir el enlace." },
            { "MOEDAS ACEITAS E REDE", "ACCEPTED COINS AND NETWORK", "MONEDAS ACEPTADAS Y RED" },
            { "Rede ", "Network ", "Red " },
            { "Hoje é dia de aniversário!", "It's a birthday today!", "¡Hoy es cumpleaños!" },
            { "Gostou do System Monitor?", "Enjoying System Monitor?", "¿Te gusta System Monitor?" },
            { "Neste 23 de dezembro, o criador deste app faz aniversário. Que tal presentear com uma doação solidária? Qualquer valor é bem-vindo. \u2764", "December 23 is the app creator's birthday. How about a solidarity donation as a gift? Any amount is welcome. \u2764", "El 23 de diciembre cumple años el creador de esta app. ¿Le regalas una donación solidaria? Cualquier importe suma. \u2764" },
            { "Este aplicativo é feito com carinho e recebe melhorias com frequência. Se ele ajuda no seu dia a dia, considere apoiar o projeto com qualquer valor. \u2764", "This app is made with care and improved often. If it helps you every day, consider supporting the project with any amount. \u2764", "Esta app está hecha con cariño y mejora a menudo. Si te ayuda cada día, apoya el proyecto con cualquier importe. \u2764" },
            { "VALOR DA DOAÇÃO (OPCIONAL)", "DONATION AMOUNT (OPTIONAL)", "IMPORTE DE LA DONACIÓN (OPCIONAL)" },
            { "CHAVE PIX", "PIX KEY", "CLAVE PIX" },
            { "Chave Pix não configurada", "Pix key not set", "Clave Pix sin configurar" },
            { "Favorecido: ", "Recipient: ", "Beneficiario: " },
            { "Edite a classe Doacao no código e recompile.", "Edit the Doacao class in the code and rebuild.", "Edita la clase Doacao en el código y recompila." },
            { "ENDEREÇO \u00B7 REDE ", "ADDRESS \u00B7 NETWORK ", "DIRECCIÓN \u00B7 RED " },
            { "Envie somente USDC ou USDT pela rede ", "Send only USDC or USDT on the network ", "Envía solo USDC o USDT por la red " },
            { "Obrigado por apoiar o projeto! \u2764", "Thank you for supporting the project! \u2764", "¡Gracias por apoyar el proyecto! \u2764" },
            { "PROCESSADOR", "PROCESSOR", "PROCESADOR" },
            { "CLOCKS", "CLOCKS", "FRECUENCIAS" },
            { "CACHE", "CACHE", "CACHÉ" },
            { "Nome", "Name", "Nombre" },
            { "Fabricante", "Manufacturer", "Fabricante" },
            { "Soquete", "Socket", "Zócalo" },
            { "Especificação", "Specification", "Especificación" },
            { "Arquitetura", "Architecture", "Arquitectura" },
            { "Núcleos / threads", "Cores / threads", "Núcleos / hilos" },
            { "Frequência atual", "Current frequency", "Frecuencia actual" },
            { "Frequência nominal", "Rated frequency", "Frecuencia nominal" },
            { "Barramento (FSB / BCLK)", "Bus (FSB / BCLK)", "Bus (FSB / BCLK)" },
            { "Multiplicador (máx.)", "Multiplier (max)", "Multiplicador (máx.)" },
            { "Nível 2 (L2)", "Level 2 (L2)", "Nivel 2 (L2)" },
            { "Nível 3 (L3)", "Level 3 (L3)", "Nivel 3 (L3)" },
            { "INSTRUÇÕES E RECURSOS", "INSTRUCTIONS AND FEATURES", "INSTRUCCIONES Y FUNCIONES" },
            { "Conjuntos", "Instruction sets", "Conjuntos" },
            { "Proteção NX", "NX protection", "Protección NX" },
            { "Sim", "Yes", "Sí" },
            { "Não", "No", "No" },
            { "Virtualização", "Virtualization", "Virtualización" },
            { "Habilitada no firmware", "Enabled in firmware", "Activada en el firmware" },
            { "Desabilitada ou não suportada", "Disabled or unsupported", "Desactivada o no compatible" },
            { "PLACA-MÃE", "MOTHERBOARD", "PLACA BASE" },
            { "Modelo", "Model", "Modelo" },
            { "Versão", "Version", "Versión" },
            { "Data", "Date", "Fecha" },
            { "COMPUTADOR", "COMPUTER", "EQUIPO" },
            { "MEMÓRIA INSTALADA", "INSTALLED MEMORY", "MEMORIA INSTALADA" },
            { "MÓDULO ", "MODULE ", "MÓDULO " },
            { "Capacidade", "Capacity", "Capacidad" },
            { "Velocidade", "Speed", "Velocidad" },
            { "Largura de dados", "Data width", "Ancho de datos" },
            { "Tipo", "Type", "Tipo" },
            { "Capacidade total", "Total capacity", "Capacidad total" },
            { "Módulos instalados", "Installed modules", "Módulos instalados" },
            { "Velocidade (efetiva)", "Speed (effective)", "Velocidad (efectiva)" },
            { "Padrão", "Standard", "Estándar" },
            { "PLACA DE VÍDEO", "GRAPHICS CARD", "TARJETA GRÁFICA" },
            { "Processador gráfico", "Graphics processor", "Procesador gráfico" },
            { "Memória de vídeo", "Video memory", "Memoria de vídeo" },
            { "4 GB ou mais", "4 GB or more", "4 GB o más" },
            { "Data do driver", "Driver date", "Fecha del controlador" },
            { "Driver", "Driver", "Controlador" },
            { "Resolução atual", "Current resolution", "Resolución actual" },
            { "Sistema", "System", "Sistema" },
            { "Instalado em", "Installed on", "Instalado el" },
            { "Ligado há", "Up for", "Encendido hace" },
            { "DISCOS", "DISKS", "DISCOS" },
            { "UNIDADES", "DRIVES", "UNIDADES" },
            { " livres de ", " free of ", " libres de " },
            { "CPU", "CPU", "CPU" },
            { "Placa-mãe", "Motherboard", "Placa base" },
            { "Memória", "Memory", "Memoria" },
            { "Gráficos", "Graphics", "Gráficos" },
            { "Informações do sistema", "System information", "Información del sistema" },
            { "Copiar relatório", "Copy report", "Copiar informe" },
            { "EM TEMPO REAL", "LIVE", "EN TIEMPO REAL" },
            { "Uso da CPU", "CPU usage", "Uso de CPU" },
            { "TEMPERATURAS (ACPI)", "TEMPERATURES (ACPI)", "TEMPERATURAS (ACPI)" },
            { "EM USO AGORA", "IN USE NOW", "EN USO AHORA" },
            { "{0:F1} GB de {1:F1} GB ({2:F0}%)", "{0:F1} GB of {1:F1} GB ({2:F0}%)", "{0:F1} GB de {1:F1} GB ({2:F0}%)" },
            { "Clock do núcleo", "Core clock", "Frecuencia del núcleo" },
            { "Clock da memória", "Memory clock", "Frecuencia de memoria" },
            { "Uso da GPU", "GPU usage", "Uso de GPU" },
            { "Temperatura", "Temperature", "Temperatura" },
            { "Cooler", "Fan", "Ventilador" },
            { "Sensores", "Sensors", "Sensores" },
            { "Aguardando leitura...", "Waiting for reading...", "Esperando lectura..." },
            { "System Monitor - Informações do sistema", "System Monitor - System information", "System Monitor - Información del sistema" },
            { "Aguarde a leitura terminar.", "Wait for the reading to finish.", "Espera a que termine la lectura." },
            { "Relatório copiado! Cole onde quiser.", "Report copied! Paste it anywhere.", "¡Informe copiado! Pégalo donde quieras." },
            { "Lendo informações do sistema...", "Reading system information...", "Leyendo información del sistema..." },
            { "Nenhuma informação disponível nesta aba.", "No information on this tab.", "No hay información en esta pestaña." },
            { "Dados lidos do Windows. Timings e voltagem da RAM exigem driver.", "Data from Windows. RAM timings and voltage need a driver.", "Datos de Windows. Timings y voltaje de RAM requieren driver." },
            { "Configurações", "Settings", "Ajustes" },
            { "MOSTRAR NA BARRA DE TAREFAS", "SHOW ON THE TASKBAR", "MOSTRAR EN LA BARRA DE TAREAS" },
            { "CPU (processador)", "CPU (processor)", "CPU (procesador)" },
            { "RAM (memória)", "RAM (memory)", "RAM (memoria)" },
            { "GPU (placa de vídeo)", "GPU (graphics card)", "GPU (tarjeta gráfica)" },
            { "ZONA TÉRMICA (ACPI)", "THERMAL ZONE (ACPI)", "ZONA TÉRMICA (ACPI)" },
            { "TRANSPARÊNCIA DA FAIXA: ", "STRIP TRANSPARENCY: ", "TRANSPARENCIA DE LA BARRA: " },
            { "INICIALIZAÇÃO", "STARTUP", "INICIO" },
            { "Inicie o app como administrador para ler os sensores e o FPS.", "Run the app as administrator to read sensors and FPS.", "Inicia la app como administrador para leer los sensores y los FPS." },
            { "Dê duplo clique que libero memória RAM", "Double-click me to free RAM", "Haz doble clic y libero memoria RAM" },
            { "Iniciar com o Windows (administrador)", "Start with Windows (administrator)", "Iniciar con Windows (administrador)" },
            { "POSIÇÃO DA FAIXA AO INICIAR", "STRIP POSITION AT STARTUP", "POSICIÓN DE LA BARRA AL INICIAR" },
            { "Ao lado do relógio", "Next to the clock", "Junto al reloj" },
            { "No meio da barra de tarefas", "Middle of the taskbar", "En el centro de la barra de tareas" },
            { "Acima da barra, à esquerda", "Above the taskbar, left", "Sobre la barra, a la izquierda" },
            { "Topo da tela, à esquerda", "Top of screen, left", "Arriba, a la izquierda" },
            { "Topo da tela, à direita", "Top of screen, right", "Arriba, a la derecha" },
            { "Você também pode arrastar a faixa com o mouse.", "You can also drag it with the mouse.", "También puedes arrastrarla con el ratón." },
            { "ZONA", "ZONE", "ZONA" },
            { "CPU: ", "CPU: ", "CPU: " },
            { "RAM: {0:F1} / {1:F1} GB  ({2:F0}%)", "RAM: {0:F1} / {1:F1} GB  ({2:F0}%)", "RAM: {0:F1} / {1:F1} GB  ({2:F0}%)" },
            { "GPU: {0:F0} °C  |  Uso {1}%  |  Cooler {2}%", "GPU: {0:F0} °C  |  Usage {1}%  |  Fan {2}%", "GPU: {0:F0} °C  |  Uso {1}%  |  Ventilador {2}%" },
            { "Hoje é aniversário do criador do app (clique no bolo)", "It's the app creator's birthday (click the cake)", "Hoy cumple años el creador (haz clic en el pastel)" },
            { "Clique: abrir painel   |   Duplo clique: limpar memória RAM", "Click: open panel   |   Double-click: free RAM", "Clic: abrir panel   |   Doble clic: liberar RAM" },
            { "Monitor ativo na barra de tarefas. Clique na faixa para abrir o painel, arraste para mover e use o botão direito para opções.", "Monitor running on the taskbar. Click the strip to open the panel, drag to move, right-click for options.", "Monitor activo en la barra de tareas. Haz clic para abrir el panel, arrastra para mover y usa el botón derecho." },
            { "Ctrl+Alt+F8: modo HUD   \u2022   Esc: fechar", "Ctrl+Alt+F8: HUD mode   \u2022   Esc: close", "Ctrl+Alt+F8: modo HUD   \u2022   Esc: cerrar" },
            { "Abrir painel", "Open panel", "Abrir panel" },
            { "\u2764  Apoiar o projeto (doação)", "\u2764  Support the project (donate)", "\u2764  Apoyar el proyecto (donación)" },
            { "Informações do sistema (CPU, placa, memória...)", "System information (CPU, board, memory...)", "Información del sistema (CPU, placa, memoria...)" },
            { "Mostrar faixa na barra de tarefas", "Show strip on the taskbar", "Mostrar la barra en la barra de tareas" },
            { "Faixa ignora o mouse (cliques passam por baixo)", "Strip ignores the mouse (clicks pass through)", "La barra ignora el ratón (los clics la atraviesan)" },
            { "Recolocar faixa ao lado da bandeja", "Move strip back next to the tray", "Volver a colocar junto a la bandeja" },
            { "Limpar memória RAM agora (duplo clique na faixa)", "Free RAM now (double-click the strip)", "Liberar RAM ahora (doble clic en la barra)" },
            { "Limpar a RAM ao iniciar o programa", "Free RAM when the program starts", "Liberar RAM al iniciar el programa" },
            { "Overlay em tela cheia (jogos)", "Full-screen overlay (games)", "Overlay en pantalla completa (juegos)" },
            { "Mostrar FPS no overlay (PresentMon.exe + Administrador)", "Show FPS on overlay (PresentMon.exe + Administrator)", "Mostrar FPS en el overlay (PresentMon.exe + Administrador)" },
            { "Canto do overlay", "Overlay corner", "Esquina del overlay" },
            { "Superior esquerdo", "Top left", "Superior izquierda" },
            { "Superior direito", "Top right", "Superior derecha" },
            { "Inferior esquerdo", "Bottom left", "Inferior izquierda" },
            { "Inferior direito", "Bottom right", "Inferior derecha" },
            { "Modo HUD transparente (Ctrl+Alt+F8)", "Transparent HUD mode (Ctrl+Alt+F8)", "Modo HUD transparente (Ctrl+Alt+F8)" },
            { "Manter painel sempre visível", "Keep panel always visible", "Mantener el panel siempre visible" },
            { "Sair", "Exit", "Salir" },
            { "Cerca de {0:F0} MB liberados. Memória livre agora: {1:F0} MB.", "About {0:F0} MB freed. Free memory now: {1:F0} MB.", "Unos {0:F0} MB liberados. Memoria libre ahora: {1:F0} MB." },
            { "A memória já estava otimizada: nada relevante para liberar.", "Memory was already optimized: nothing significant to free.", "La memoria ya estaba optimizada: nada relevante que liberar." },
            { "Memória RAM", "RAM memory", "Memoria RAM" },
            { "Zona térmica ", "Thermal zone ", "Zona térmica " },
            { "Zona térmica", "Thermal zone", "Zona térmica" },
            { "Iniciando leitura...", "Starting reading...", "Iniciando lectura..." },
            { "Atualizado às ", "Updated at ", "Actualizado a las " },
            { "MEMÓRIA RAM", "RAM MEMORY", "MEMORIA RAM" },
            { "PLACA DE VÍDEO (GPU)", "GRAPHICS CARD (GPU)", "TARJETA GRÁFICA (GPU)" },
            { "USO", "USAGE", "USO" },
            { "COOLER", "FAN", "VENTILADOR" },
            { "CLOCK", "CLOCK", "FRECUENCIA" },
            { "Aguardando sensores...", "Waiting for sensors...", "Esperando sensores..." },
            { "SENSORES PLACA-MÃE / BIOS (ACPI)", "MOTHERBOARD / BIOS SENSORS (ACPI)", "SENSORES PLACA BASE / BIOS (ACPI)" },
            { "Nenhum sensor exposto (execute como Administrador)", "No sensor exposed (run as Administrator)", "Ningún sensor expuesto (ejecuta como Administrador)" },
            { "ARMAZENAMENTO (S.M.A.R.T.)", "STORAGE (S.M.A.R.T.)", "ALMACENAMIENTO (S.M.A.R.T.)" },
            { "Lendo discos...", "Reading disks...", "Leyendo discos..." },
            { "HISTÓRICO TÉRMICO", "THERMAL HISTORY", "HISTORIAL TÉRMICO" },
            { "Coletando dados...", "Collecting data...", "Recopilando datos..." },
        };

        public static string T(string pt)
        {
            if (Idioma == 0 || pt == null) return pt;
            for (int i = 0; i < tabela.GetLength(0); i++)
                if (tabela[i, 0] == pt) return tabela[i, Idioma];
            return pt;
        }

        // converte um texto já exibido no idioma anterior para o idioma atual
        public static string Converter(string texto, int anterior)
        {
            for (int i = 0; i < tabela.GetLength(0); i++)
                if (tabela[i, anterior] == texto) return tabela[i, Idioma];
            return texto;
        }

        public static int DoWindows()
        {
            string l = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            return l == "pt" ? 0 : (l == "es" ? 2 : 1);
        }
    }

    // ------------------------------------------------------------------
    //  Tema visual, escala (DPI) e utilitários de desenho
    // ------------------------------------------------------------------
    internal static class Tema
    {
        public static readonly Color Fundo = Color.FromArgb(13, 15, 20);
        public static readonly Color Topo = Color.FromArgb(17, 19, 25);
        public static readonly Color Card = Color.FromArgb(22, 25, 32);
        public static readonly Color CardBorda = Color.FromArgb(38, 43, 54);
        public static readonly Color Trilho = Color.FromArgb(35, 40, 51);
        public static readonly Color Plot = Color.FromArgb(16, 18, 24);
        public static readonly Color FaixaFundo = Color.FromArgb(20, 22, 28);
        public static readonly Color TextoPrincipal = Color.FromArgb(236, 240, 246);
        public static readonly Color TextoSecundario = Color.FromArgb(139, 152, 173);
        public static readonly Color Destaque = Color.FromArgb(56, 189, 248);
        public static readonly Color Verde = Color.FromArgb(52, 211, 153);
        public static readonly Color Amarelo = Color.FromArgb(251, 191, 36);
        public static readonly Color Vermelho = Color.FromArgb(248, 113, 113);

        public const TextFormatFlags Esq = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
        public const TextFormatFlags Dir = TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
        public const TextFormatFlags Centro = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;

        public static float Esc = 1f;
        public static string NomeFonteIcones;

        public static int S(int v) { return (int)Math.Round(v * Esc); }

        public static void Iniciar()
        {
            try
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                    Esc = Math.Max(1f, g.DpiX / 96f);
            }
            catch { Esc = 1f; }

            NomeFonteIcones = null;
            try
            {
                bool fluent = false, mdl2 = false;
                foreach (FontFamily ff in FontFamily.Families)
                {
                    if (ff.Name == "Segoe Fluent Icons") fluent = true;
                    else if (ff.Name == "Segoe MDL2 Assets") mdl2 = true;
                }
                if (fluent) NomeFonteIcones = "Segoe Fluent Icons";
                else if (mdl2) NomeFonteIcones = "Segoe MDL2 Assets";
            }
            catch { }
        }

        public static Color Nivel(double valor, double atencao, double critico)
        {
            if (valor >= critico) return Vermelho;
            if (valor >= atencao) return Amarelo;
            return Verde;
        }

        public static GraphicsPath Arredondado(RectangleF r, float raio)
        {
            GraphicsPath p = new GraphicsPath();
            float d = Math.Min(raio * 2f, Math.Min(r.Width, r.Height));
            if (d <= 0.5f) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Texto(Graphics g, string t, Font f, Color c, int x, int y, int w, int h, TextFormatFlags fl)
        {
            if (string.IsNullOrEmpty(t)) return;
            TextRenderer.DrawText(g, t, f, new Rectangle(x, y, w, h), c,
                fl | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }

        public static Size Medir(string t, Font f)
        {
            return TextRenderer.MeasureText(t, f, new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }

        // Logo: fundo metade verde e metade azul neon, um monitor de PC e um controle de jogo
        public static void DesenharLogo(Graphics g, RectangleF r)
        {
            SmoothingMode antigo = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color verde = Color.FromArgb(0, 224, 90);
            Color azul = Color.FromArgb(0, 110, 255);
            Color escuro = Color.FromArgb(8, 18, 40);

            using (GraphicsPath p = Arredondado(r, r.Width * 0.26f))
            {
                using (SolidBrush b = new SolidBrush(verde))
                    g.FillPath(b, p);
                GraphicsState estado = g.Save();
                g.SetClip(p, CombineMode.Intersect);
                using (SolidBrush b = new SolidBrush(azul))
                    g.FillPolygon(b, new PointF[] { new PointF(r.Right, r.Top), new PointF(r.Right, r.Bottom), new PointF(r.Left, r.Bottom) });
                g.Restore(estado);
            }

            // desenho em uma grade de 100 x 100
            GraphicsState grade = g.Save();
            g.TranslateTransform(r.X, r.Y);
            g.ScaleTransform(r.Width / 100f, r.Height / 100f);

            // monitor
            Bloco(g, 12, 13, 76, 54, 7, Color.White);
            Bloco(g, 17, 18, 66, 44, 3, escuro);
            using (Pen pen = new Pen(verde, 5.5f))
            {
                pen.LineJoin = LineJoin.Round;
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawLines(pen, new PointF[] { new PointF(22, 39), new PointF(35, 39), new PointF(42, 25),
                    new PointF(52, 52), new PointF(59, 35), new PointF(78, 35) });
            }

            // controle de jogo (com contorno escuro)
            Controle(g, 3, escuro);
            Controle(g, 0, Color.White);
            Bloco(g, 33, 66, 14, 4.6f, 1, escuro);
            Bloco(g, 37.7f, 61.3f, 4.6f, 14, 1, escuro);
            Bola(g, 58, 71, 3.6f, azul);
            Bola(g, 66, 64, 3.6f, verde);

            g.Restore(grade);
            g.SmoothingMode = antigo;
        }

        private static void Bloco(Graphics g, float x, float y, float w, float h, float raio, Color cor)
        {
            using (GraphicsPath p = Arredondado(new RectangleF(x, y, w, h), raio))
            using (SolidBrush b = new SolidBrush(cor))
                g.FillPath(b, p);
        }

        private static void Bola(Graphics g, float cx, float cy, float raio, Color cor)
        {
            using (SolidBrush b = new SolidBrush(cor))
                g.FillEllipse(b, cx - raio, cy - raio, raio * 2, raio * 2);
        }

        private static void Controle(Graphics g, float borda, Color cor)
        {
            Bloco(g, 28 - borda, 57 - borda, 44 + 2 * borda, 22 + 2 * borda, 11 + borda, cor);
            Bola(g, 33, 76, 10 + borda, cor);
            Bola(g, 67, 76, 10 + borda, cor);
        }

        public static Icon CriarIconeApp()
        {
            using (Bitmap bmp = new Bitmap(64, 64, PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                DesenharLogo(g, new RectangleF(2, 2, 60, 60));
                return Icon.FromHandle(bmp.GetHicon());
            }
        }
    }

    // ------------------------------------------------------------------
    //  Dados lidos do hardware
    // ------------------------------------------------------------------
    public class DadosHardware
    {
        public string CpuNome = I18n.T("Carregando...");
        public int CpuUso = 0;

        public List<KeyValuePair<string, double>> PlacaZonas = new List<KeyValuePair<string, double>>();
        public double PlacaTempPrincipal = 0;

        public double RamUsadaGB = 0;
        public double RamTotalGB = 0;
        public double RamLivreGB = 0;
        public double RamPct = 0;

        public string GpuNome = I18n.T("Detectando GPU...");
        public double GpuTemp = 0;
        public int GpuCoolerPct = 0;
        public int GpuUsoPct = 0;
        public int GpuClockMHz = 0;
        public int GpuMemClockMHz = 0;
        public string GpuStatusMsg = "";

        public List<KeyValuePair<string, int>> Discos = new List<KeyValuePair<string, int>>();
        public string DiscoStatusMsg = "";
    }

    // ------------------------------------------------------------------
    //  Configuração salva em %AppData%\MeuMonitorNativo\config.ini
    // ------------------------------------------------------------------
    public class Configuracao
    {
        public bool FaixaVisivel = true;
        public bool FaixaPersonalizada = false;
        public int FaixaX = 0;
        public int FaixaY = 0;
        public bool FaixaIgnoraMouse = false;
        public int Bandeira = I18n.DoWindows();   // idioma: 0 = Brasil, 1 = EUA, 2 = Espanha
        public int Transparencia = 4;   // transparência da faixa, de 0 a 70 (%)
        public bool MostrarCpu = true;
        public bool MostrarRam = true;
        public bool MostrarGpu = true;
        public bool MostrarPlaca = true;
        public int PosicaoFaixa = 0;   // 0 = relógio, 1 = meio da barra, 2 = acima da barra (esq.), 3 = topo esq., 4 = topo dir.
        public bool FixarPainel = false;
        public bool DicaMostrada = false;
        public bool LimparAoIniciar = true;
        public bool OverlayTelaCheia = true;
        public bool MostrarFps = true;
        public int OverlayCanto = 0;   // 0 = sup. esquerdo, 1 = sup. direito, 2 = inf. esquerdo, 3 = inf. direito

        private static string Pasta()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MeuMonitorNativo");
        }

        public static Configuracao Carregar()
        {
            Configuracao c = new Configuracao();
            try
            {
                string arq = Path.Combine(Pasta(), "config.ini");
                if (!File.Exists(arq)) return c;
                foreach (string linha in File.ReadAllLines(arq))
                {
                    int i = linha.IndexOf('=');
                    if (i <= 0) continue;
                    string k = linha.Substring(0, i).Trim();
                    string v = linha.Substring(i + 1).Trim();
                    int n;
                    switch (k)
                    {
                        case "FaixaVisivel": c.FaixaVisivel = v == "1"; break;
                        case "FaixaPersonalizada": c.FaixaPersonalizada = v == "1"; break;
                        case "FaixaX": if (int.TryParse(v, out n)) c.FaixaX = n; break;
                        case "FaixaY": if (int.TryParse(v, out n)) c.FaixaY = n; break;
                        case "FaixaIgnoraMouse": c.FaixaIgnoraMouse = v == "1"; break;
                        case "Bandeira": if (int.TryParse(v, out n) && n >= 0 && n < 3) c.Bandeira = n; break;
                        case "Transparencia": if (int.TryParse(v, out n) && n >= 0 && n <= 70) c.Transparencia = n; break;
                        case "MostrarCpu": c.MostrarCpu = v == "1"; break;
                        case "MostrarRam": c.MostrarRam = v == "1"; break;
                        case "MostrarGpu": c.MostrarGpu = v == "1"; break;
                        case "MostrarPlaca": c.MostrarPlaca = v == "1"; break;
                        case "PosicaoFaixa": if (int.TryParse(v, out n) && n >= 0 && n <= 4) c.PosicaoFaixa = n; break;
                        case "FixarPainel": c.FixarPainel = v == "1"; break;
                        case "DicaMostrada": c.DicaMostrada = v == "1"; break;
                        case "LimparAoIniciar": c.LimparAoIniciar = v == "1"; break;
                        case "OverlayTelaCheia": c.OverlayTelaCheia = v == "1"; break;
                        case "MostrarFps": c.MostrarFps = v == "1"; break;
                        case "OverlayCanto": if (int.TryParse(v, out n) && n >= 0 && n <= 3) c.OverlayCanto = n; break;
                    }
                }
            }
            catch { }
            return c;
        }

        public void Salvar()
        {
            try
            {
                Directory.CreateDirectory(Pasta());
                File.WriteAllLines(Path.Combine(Pasta(), "config.ini"), new string[]
                {
                    "FaixaVisivel=" + (FaixaVisivel ? "1" : "0"),
                    "FaixaPersonalizada=" + (FaixaPersonalizada ? "1" : "0"),
                    "FaixaX=" + FaixaX,
                    "FaixaY=" + FaixaY,
                    "FaixaIgnoraMouse=" + (FaixaIgnoraMouse ? "1" : "0"),
                    "Bandeira=" + Bandeira,
                    "Transparencia=" + Transparencia,
                    "MostrarCpu=" + (MostrarCpu ? "1" : "0"),
                    "MostrarRam=" + (MostrarRam ? "1" : "0"),
                    "MostrarGpu=" + (MostrarGpu ? "1" : "0"),
                    "MostrarPlaca=" + (MostrarPlaca ? "1" : "0"),
                    "PosicaoFaixa=" + PosicaoFaixa,
                    "FixarPainel=" + (FixarPainel ? "1" : "0"),
                    "DicaMostrada=" + (DicaMostrada ? "1" : "0"),
                    "LimparAoIniciar=" + (LimparAoIniciar ? "1" : "0"),
                    "OverlayTelaCheia=" + (OverlayTelaCheia ? "1" : "0"),
                    "MostrarFps=" + (MostrarFps ? "1" : "0"),
                    "OverlayCanto=" + OverlayCanto
                });
            }
            catch { }
        }
    }

    // ------------------------------------------------------------------
    //  Leitura do hardware em thread própria, com prioridade baixa
    //  (não compete com o seu trabalho e não trava a interface)
    // ------------------------------------------------------------------
    public class LeitorHardware
    {
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate IntPtr ADL_Main_Memory_Alloc(int iSize);

        [StructLayout(LayoutKind.Sequential)]
        private struct ADLTemperature { public int iSize; public int iTemperature; }

        [StructLayout(LayoutKind.Sequential)]
        private struct ADLFanSpeedValue { public int iSize; public int iSpeedType; public int iFanSpeed; public int iFlags; }

        [StructLayout(LayoutKind.Sequential)]
        private struct ADLPMActivity
        {
            public int iSize; public int iEngineClock; public int iMemoryClock; public int iVddc;
            public int iActivityPercent; public int iCurrentPerformanceLevel; public int iCurrentBusSpeed;
            public int iCurrentBusLanes; public int iMaximumBusLanes; public int iReserved;
        }

        [DllImport("atiadlxx.dll", CallingConvention = CallingConvention.StdCall)]
        private static extern int ADL_Main_Control_Create(ADL_Main_Memory_Alloc callback, int iEnumConnectedAdapters);

        [DllImport("atiadlxx.dll", CallingConvention = CallingConvention.StdCall)]
        private static extern int ADL_Main_Control_Destroy();

        [DllImport("atiadlxx.dll", CallingConvention = CallingConvention.StdCall)]
        private static extern int ADL_Overdrive5_Temperature_Get(int iAdapterIndex, int iThermalControllerIndex, ref ADLTemperature lpTemperature);

        [DllImport("atiadlxx.dll", CallingConvention = CallingConvention.StdCall)]
        private static extern int ADL_Overdrive5_FanSpeed_Get(int iAdapterIndex, int iThermalControllerIndex, ref ADLFanSpeedValue lpFanSpeedValue);

        [DllImport("atiadlxx.dll", CallingConvention = CallingConvention.StdCall)]
        private static extern int ADL_Overdrive5_CurrentActivity_Get(int iAdapterIndex, ref ADLPMActivity lpActivity);

        // ---- NVIDIA: NVML (instalado junto com o driver NVIDIA, em System32\nvml.dll) ----
        [StructLayout(LayoutKind.Sequential)]
        private struct NvmlUtilization { public uint gpu; public uint memory; }

        [DllImport("nvml.dll")] private static extern int nvmlInit_v2();
        [DllImport("nvml.dll")] private static extern int nvmlShutdown();
        [DllImport("nvml.dll")] private static extern int nvmlDeviceGetHandleByIndex_v2(uint index, out IntPtr device);
        [DllImport("nvml.dll")] private static extern int nvmlDeviceGetName(IntPtr device, StringBuilder name, uint length);
        [DllImport("nvml.dll")] private static extern int nvmlDeviceGetTemperature(IntPtr device, int sensorType, out uint temp);
        [DllImport("nvml.dll")] private static extern int nvmlDeviceGetFanSpeed(IntPtr device, out uint speed);
        [DllImport("nvml.dll")] private static extern int nvmlDeviceGetUtilizationRates(IntPtr device, out NvmlUtilization util);
        [DllImport("nvml.dll")] private static extern int nvmlDeviceGetClockInfo(IntPtr device, int type, out uint clock);

        private bool nvOk;
        private IntPtr nvDevice = IntPtr.Zero;
        private string nvNome = "";

        private static readonly ADL_Main_Memory_Alloc memAlloc = new ADL_Main_Memory_Alloc(AlocarAdl);
        private static IntPtr AlocarAdl(int size) { return Marshal.AllocHGlobal(size); }

        public event Action<DadosHardware> NovaLeitura;
        public volatile int IntervaloMs = 2000;

        private System.Threading.Thread thread;
        private volatile bool parar;
        private readonly System.Threading.ManualResetEvent sinal = new System.Threading.ManualResetEvent(false);

        private System.Diagnostics.PerformanceCounter cpuContador;
        private string cpuNome = I18n.T("CPU");
        private string gpuNome = "GPU";
        private bool adlOk;
        private string adlMsg = "";
        private int ciclo;
        private List<KeyValuePair<string, int>> discosCache = new List<KeyValuePair<string, int>>();
        private string discoMsg = "";

        public void Iniciar()
        {
            thread = new System.Threading.Thread(Laco);
            thread.IsBackground = true;
            thread.Priority = System.Threading.ThreadPriority.BelowNormal;
            thread.Name = "LeitorHardware";
            thread.Start();
        }

        public void Parar() { parar = true; sinal.Set(); }
        public void ForcarAgora() { sinal.Set(); }

        private void Laco()
        {
            try { InicializarFixos(); } catch { }
            sinal.WaitOne(500);
            sinal.Reset();

            while (!parar)
            {
                try
                {
                    DadosHardware d = LerTudo();
                    Action<DadosHardware> h = NovaLeitura;
                    if (h != null && !parar) h(d);
                }
                catch { }
                sinal.WaitOne(IntervaloMs);
                sinal.Reset();
            }

            if (adlOk) { try { ADL_Main_Control_Destroy(); } catch { } }
            if (nvOk) { try { nvmlShutdown(); } catch { } }
        }

        private static string Texto(ManagementBaseObject o, string campo)
        {
            object v = o[campo];
            return v == null ? "" : v.ToString().Trim();
        }

        private void InicializarFixos()
        {
            // Nome da CPU (uma vez só)
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT Name FROM Win32_Processor"))
                using (ManagementObjectCollection col = s.Get())
                {
                    foreach (ManagementBaseObject o in col)
                    {
                        try
                        {
                            string n = Texto(o, "Name");
                            if (n.Length > 0) cpuNome = n.Replace("(R)", "").Replace("(TM)", "").Replace("  ", " ").Trim();
                        }
                        finally { o.Dispose(); }
                    }
                }
            }
            catch { cpuNome = I18n.T("Processador"); }

            // Contador de desempenho: bem mais leve e preciso que o WMI para o uso de CPU
            try
            {
                cpuContador = new System.Diagnostics.PerformanceCounter("Processor", "% Processor Time", "_Total");
                cpuContador.NextValue();
            }
            catch { cpuContador = null; }

            // Nome da GPU (prefere AMD, já que os sensores usam a API da AMD)
            try
            {
                string ultima = "";
                string amd = "";
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT Name FROM Win32_VideoController"))
                using (ManagementObjectCollection col = s.Get())
                {
                    foreach (ManagementBaseObject o in col)
                    {
                        try
                        {
                            string n = Texto(o, "Name");
                            if (n.Length == 0) continue;
                            ultima = n;
                            if (n.IndexOf("AMD", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                n.IndexOf("Radeon", StringComparison.OrdinalIgnoreCase) >= 0) amd = n;
                        }
                        finally { o.Dispose(); }
                    }
                }
                gpuNome = amd.Length > 0 ? amd : (ultima.Length > 0 ? ultima : "GPU");
            }
            catch { gpuNome = "GPU"; }

            // NVIDIA (NVML): tem prioridade sobre a AMD quando presente
            InicializarNvidia();
            if (nvOk) gpuNome = nvNome;

            // Driver AMD: inicializa uma vez (antes era criado/destruído a cada leitura)
            try
            {
                adlOk = ADL_Main_Control_Create(memAlloc, 1) == 0;
                if (!adlOk) adlMsg = "Driver AMD não respondeu.";
            }
            catch
            {
                adlOk = false;
                adlMsg = "Driver AMD (atiadlxx.dll) indisponível.";
            }
        }

        private DadosHardware LerTudo()
        {
            DadosHardware d = new DadosHardware();
            d.CpuNome = cpuNome;
            d.CpuUso = LerCpu();
            LerZonasTermicas(d);
            LerRam(d);
            d.GpuNome = gpuNome;
            if (nvOk) LerSensoresNvidia(d);
            else LerSensoresAmd(d);

            // S.M.A.R.T. é a consulta mais pesada: só a cada ~5 ciclos
            if (ciclo % 5 == 0)
            {
                try
                {
                    string msg;
                    List<KeyValuePair<string, int>> lista = LerDiscos(out msg);
                    discosCache = lista;
                    discoMsg = msg;
                }
                catch
                {
                    discosCache = new List<KeyValuePair<string, int>>();
                    discoMsg = "Leitura S.M.A.R.T. indisponível.";
                }
            }
            d.Discos = discosCache;
            d.DiscoStatusMsg = discoMsg;
            ciclo++;
            return d;
        }

        private int LerCpu()
        {
            if (cpuContador != null)
            {
                try
                {
                    float v = cpuContador.NextValue();
                    return (int)Math.Round(Math.Max(0f, Math.Min(100f, v)));
                }
                catch { cpuContador = null; }
            }
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT LoadPercentage FROM Win32_Processor"))
                using (ManagementObjectCollection col = s.Get())
                {
                    foreach (ManagementBaseObject o in col)
                    {
                        try { if (o["LoadPercentage"] != null) return Convert.ToInt32(o["LoadPercentage"]); }
                        finally { o.Dispose(); }
                    }
                }
            }
            catch { }
            return 0;
        }

        private void LerZonasTermicas(DadosHardware d)
        {
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(@"root\WMI", "SELECT InstanceName, CurrentTemperature FROM MSAcpi_ThermalZoneTemperature"))
                using (ManagementObjectCollection col = s.Get())
                {
                    foreach (ManagementBaseObject o in col)
                    {
                        try
                        {
                            string instancia = o["InstanceName"] != null ? o["InstanceName"].ToString() : I18n.T("Sensor");
                            string nome = instancia.Replace("ACPI\\ThermalZone\\", I18n.T("Zona ")).Replace("_0", "");
                            double celsius = (Convert.ToDouble(o["CurrentTemperature"]) / 10.0) - 273.15;
                            if (celsius > 0 && celsius < 150)
                            {
                                if (d.PlacaTempPrincipal == 0) d.PlacaTempPrincipal = celsius;
                                d.PlacaZonas.Add(new KeyValuePair<string, double>(nome, celsius));
                            }
                        }
                        finally { o.Dispose(); }
                    }
                }
            }
            catch { }
        }

        private void LerRam(DadosHardware d)
        {
            try
            {
                Nativo.MEMORYSTATUSEX m = new Nativo.MEMORYSTATUSEX();
                m.dwLength = (uint)Marshal.SizeOf(typeof(Nativo.MEMORYSTATUSEX));
                if (Nativo.GlobalMemoryStatusEx(ref m) && m.ullTotalPhys > 0)
                {
                    double total = m.ullTotalPhys;
                    double livre = m.ullAvailPhys;
                    double usada = total - livre;
                    const double GB = 1073741824.0;
                    d.RamTotalGB = total / GB;
                    d.RamLivreGB = livre / GB;
                    d.RamUsadaGB = usada / GB;
                    d.RamPct = (usada / total) * 100.0;
                }
            }
            catch { }
        }

        // ---- NVIDIA: inicializa o NVML e pega o nome da primeira GPU ----
        private void InicializarNvidia()
        {
            try
            {
                if (nvmlInit_v2() != 0) return;
                IntPtr dev;
                if (nvmlDeviceGetHandleByIndex_v2(0, out dev) != 0) { nvmlShutdown(); return; }
                nvDevice = dev;
                StringBuilder nome = new StringBuilder(96);
                if (nvmlDeviceGetName(dev, nome, (uint)nome.Capacity) == 0) nvNome = nome.ToString().Trim();
                if (nvNome.Length == 0) nvNome = "NVIDIA GPU";
                nvOk = true;
            }
            catch { nvOk = false; }   // sem driver NVIDIA (nvml.dll ausente) ou GPU sem suporte ao NVML
        }

        private void LerSensoresNvidia(DadosHardware d)
        {
            try
            {
                uint v;
                if (nvmlDeviceGetTemperature(nvDevice, 0, out v) == 0) d.GpuTemp = v;          // 0 = sensor da GPU
                if (nvmlDeviceGetFanSpeed(nvDevice, out v) == 0) d.GpuCoolerPct = (int)v;       // falha em alguns notebooks
                NvmlUtilization uso;
                if (nvmlDeviceGetUtilizationRates(nvDevice, out uso) == 0) d.GpuUsoPct = (int)uso.gpu;
                if (nvmlDeviceGetClockInfo(nvDevice, 0, out v) == 0) d.GpuClockMHz = (int)v;    // 0 = núcleo gráfico
                if (nvmlDeviceGetClockInfo(nvDevice, 2, out v) == 0) d.GpuMemClockMHz = (int)v; // 2 = memória
            }
            catch { d.GpuStatusMsg = "Erro ao ler sensores da GPU."; }
        }

        private void LerSensoresAmd(DadosHardware d)
        {
            if (!adlOk) { d.GpuStatusMsg = adlMsg; return; }
            try
            {
                ADLTemperature t = new ADLTemperature();
                t.iSize = Marshal.SizeOf(typeof(ADLTemperature));
                if (ADL_Overdrive5_Temperature_Get(0, 0, ref t) == 0)
                    d.GpuTemp = t.iTemperature / 1000.0;

                ADLFanSpeedValue fan = new ADLFanSpeedValue();
                fan.iSize = Marshal.SizeOf(typeof(ADLFanSpeedValue));
                fan.iSpeedType = 1;
                if (ADL_Overdrive5_FanSpeed_Get(0, 0, ref fan) == 0)
                    d.GpuCoolerPct = fan.iFanSpeed;

                ADLPMActivity a = new ADLPMActivity();
                a.iSize = Marshal.SizeOf(typeof(ADLPMActivity));
                if (ADL_Overdrive5_CurrentActivity_Get(0, ref a) == 0)
                {
                    d.GpuUsoPct = a.iActivityPercent;
                    d.GpuClockMHz = a.iEngineClock / 100;
                    d.GpuMemClockMHz = a.iMemoryClock / 100;
                }
            }
            catch { d.GpuStatusMsg = "Erro ao ler sensores da GPU."; }
        }

        private List<KeyValuePair<string, int>> LerDiscos(out string msg)
        {
            msg = "";
            List<KeyValuePair<string, int>> lista = new List<KeyValuePair<string, int>>();
            List<KeyValuePair<string, string>> nomes = new List<KeyValuePair<string, string>>();

            using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT PNPDeviceID, Model FROM Win32_DiskDrive"))
            using (ManagementObjectCollection col = s.Get())
            {
                foreach (ManagementBaseObject o in col)
                {
                    try
                    {
                        string pnp = Texto(o, "PNPDeviceID").ToLower();
                        string modelo = Texto(o, "Model");
                        if (modelo.Length == 0) modelo = I18n.T("Disco");
                        if (pnp.Length > 0) nomes.Add(new KeyValuePair<string, string>(pnp, modelo));
                    }
                    finally { o.Dispose(); }
                }
            }

            using (ManagementObjectSearcher s = new ManagementObjectSearcher(@"root\WMI", "SELECT InstanceName, VendorSpecific FROM MSStorageDriver_FailurePredictData"))
            using (ManagementObjectCollection col = s.Get())
            {
                foreach (ManagementBaseObject o in col)
                {
                    try
                    {
                        string instancia = o["InstanceName"] != null ? o["InstanceName"].ToString().ToLower() : "";
                        byte[] bytes = o["VendorSpecific"] as byte[];
                        if (bytes == null || bytes.Length < 362) continue;

                        for (int i = 2; i + 11 < bytes.Length; i += 12)
                        {
                            byte id = bytes[i];
                            if (id != 194 && id != 190) continue;
                            int temp = bytes[i + 5];
                            if (temp > 10 && temp < 100)
                            {
                                string nome = I18n.T("Disco ") + (lista.Count + 1);
                                bool achou = false;
                                foreach (KeyValuePair<string, string> kv in nomes)
                                {
                                    if (instancia.Contains(kv.Key)) { nome = kv.Value; achou = true; break; }
                                }
                                if (!achou && nomes.Count == 1) nome = nomes[0].Value;
                                lista.Add(new KeyValuePair<string, int>(nome, temp));
                                break;
                            }
                        }
                    }
                    finally { o.Dispose(); }
                }
            }

            if (lista.Count == 0) msg = "Nenhum sensor S.M.A.R.T. encontrado.";
            return lista;
        }
    }

    // ------------------------------------------------------------------
    //  FPS (opcional): usa o PresentMon.exe (Intel, código aberto) colocado ao lado do programa.
    //  Ele lê os eventos de apresentação de quadros do próprio Windows (ETW); nada é injetado nos jogos.
    //  Exige executar como Administrador (ou usuário no grupo "Performance Log Users").
    // ------------------------------------------------------------------
    public class LeitorFps
    {
        private System.Diagnostics.Process proc;
        private readonly object trava = new object();
        private readonly Dictionary<int, Queue<long>> quadros = new Dictionary<int, Queue<long>>();
        private string caminho;
        private bool procurou;
        private long ultimaTentativa = -100000;
        public volatile string Erro = "";

        private static long AgoraMs()
        {
            return System.Diagnostics.Stopwatch.GetTimestamp() * 1000L / System.Diagnostics.Stopwatch.Frequency;
        }

        private string CaminhoExe()
        {
            if (!procurou)
            {
                procurou = true;
                try
                {
                    string[] a = Directory.GetFiles(AppDomain.CurrentDomain.BaseDirectory, "PresentMon*.exe");
                    if (a.Length > 0) caminho = a[0];
                }
                catch { }
            }
            return caminho;
        }

        public bool Disponivel { get { return CaminhoExe() != null; } }

        public void Ativar()
        {
            try
            {
                if (proc != null && !proc.HasExited) return;
                string exe = CaminhoExe();
                if (exe == null) { Erro = I18n.T("PresentMon.exe não encontrado ao lado do programa."); return; }

                long agora = AgoraMs();
                if (agora - ultimaTentativa < 15000) return;   // não fica tentando em loop
                ultimaTentativa = agora;

                System.Diagnostics.ProcessStartInfo psi = new System.Diagnostics.ProcessStartInfo(exe,
                    "--stop_existing_session --output_stdout --no_console_stats");
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                Erro = "";

                System.Diagnostics.Process p = System.Diagnostics.Process.Start(psi);
                proc = p;
                p.ErrorDataReceived += delegate(object s, System.Diagnostics.DataReceivedEventArgs e)
                {
                    if (!string.IsNullOrEmpty(e.Data)) Erro = e.Data;
                };
                p.BeginErrorReadLine();

                System.Threading.Thread t = new System.Threading.Thread(LerSaida);
                t.IsBackground = true;
                t.Priority = System.Threading.ThreadPriority.BelowNormal;
                t.Start(p);
            }
            catch (Exception ex) { Erro = ex.Message; proc = null; }
        }

        // Cada linha do CSV é um quadro apresentado; contamos quantos chegaram no último segundo.
        private void LerSaida(object o)
        {
            System.Diagnostics.Process p = (System.Diagnostics.Process)o;
            int colPid = -1;
            try
            {
                string linha;
                while ((linha = p.StandardOutput.ReadLine()) != null)
                {
                    string[] c = linha.Split(',');
                    if (colPid < 0)
                    {
                        for (int i = 0; i < c.Length; i++)
                            if (c[i].Trim().Equals("ProcessID", StringComparison.OrdinalIgnoreCase)) colPid = i;
                        continue;
                    }
                    int pid;
                    if (c.Length > colPid && int.TryParse(c[colPid].Trim(), out pid)) Registrar(pid);
                }
            }
            catch { }
        }

        private void Registrar(int pid)
        {
            long agora = AgoraMs();
            lock (trava)
            {
                Queue<long> q;
                if (!quadros.TryGetValue(pid, out q)) { q = new Queue<long>(); quadros[pid] = q; }
                q.Enqueue(agora);
                while (q.Count > 0 && agora - q.Peek() > 1000) q.Dequeue();
            }
        }

        public double ObterFps(int pid)
        {
            long agora = AgoraMs();
            lock (trava)
            {
                Queue<long> q;
                if (!quadros.TryGetValue(pid, out q)) return 0;
                while (q.Count > 0 && agora - q.Peek() > 1000) q.Dequeue();
                return q.Count;
            }
        }

        public void Desativar() { Desativar(false); }

        public void Desativar(bool sincrono)
        {
            bool tinha = proc != null;
            try { if (proc != null && !proc.HasExited) proc.Kill(); } catch { }
            proc = null;
            lock (trava) { quadros.Clear(); }
            if (!tinha) return;

            // encerrar o processo não fecha a sessão ETW: pedimos ao PresentMon para fechá-la
            string exe = CaminhoExe();
            if (exe == null) return;
            System.Threading.WaitCallback fechar = delegate(object x)
            {
                try
                {
                    System.Diagnostics.ProcessStartInfo psi = new System.Diagnostics.ProcessStartInfo(exe, "--terminate_existing_session");
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    using (System.Diagnostics.Process q = System.Diagnostics.Process.Start(psi))
                        q.WaitForExit(3000);
                }
                catch { }
            };
            if (sincrono) fechar(null);
            else System.Threading.ThreadPool.QueueUserWorkItem(fechar);
        }
    }

    // ------------------------------------------------------------------
    //  Controles de interface
    // ------------------------------------------------------------------
    public class PainelSuave : Panel
    {
        public PainelSuave()
        {
            this.SetStyle(ControlStyles.AllPaintingInWmPaint |
                          ControlStyles.UserPaint |
                          ControlStyles.OptimizedDoubleBuffer |
                          ControlStyles.ResizeRedraw, true);
            this.UpdateStyles();
        }
    }

    // Botão plano com ícone (fonte de ícones do Windows) e efeito de hover
    public class BotaoIcone : Control
    {
        public string Glyph;
        public string Fallback;
        public Color CorFundo = Tema.Topo;
        public Color CorHover = Color.FromArgb(40, 46, 58);
        public Color CorIcone = Tema.TextoSecundario;
        public Color CorIconeHover = Tema.TextoPrincipal;
        public bool Ativo;

        private bool hover;
        private readonly Font fonte;
        private Font fonteTexto;

        public BotaoIcone(string glyph, string fallback)
        {
            Glyph = glyph;
            Fallback = fallback;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            TabStop = false;
            fonte = Tema.NomeFonteIcones != null
                ? new Font(Tema.NomeFonteIcones, 9f)
                : new Font("Segoe UI", 9f, FontStyle.Bold);
        }

        // usa um caractere de texto (ex.: coração) em vez do glifo da fonte de ícones
        public void UsarTexto(string nomeFonte, float pt)
        {
            fonteTexto = new Font(nomeFonte, pt);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(hover ? CorHover : CorFundo);
            Color cor = Ativo ? Tema.Destaque : (hover ? CorIconeHover : CorIcone);
            string txt = (fonteTexto == null && Tema.NomeFonteIcones != null) ? Glyph : Fallback;
            TextRenderer.DrawText(g, txt, fonteTexto != null ? fonteTexto : fonte, ClientRectangle, cor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                fonte.Dispose();
                if (fonteTexto != null) fonteTexto.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // Tema escuro para o menu de contexto
    public class CoresMenuEscuro : ProfessionalColorTable
    {
        private static readonly Color fundo = Color.FromArgb(28, 31, 40);
        private static readonly Color sel = Color.FromArgb(44, 50, 64);
        public override Color ToolStripDropDownBackground { get { return fundo; } }
        public override Color ImageMarginGradientBegin { get { return fundo; } }
        public override Color ImageMarginGradientMiddle { get { return fundo; } }
        public override Color ImageMarginGradientEnd { get { return fundo; } }
        public override Color MenuBorder { get { return Tema.CardBorda; } }
        public override Color MenuItemBorder { get { return sel; } }
        public override Color MenuItemSelected { get { return sel; } }
        public override Color MenuItemSelectedGradientBegin { get { return sel; } }
        public override Color MenuItemSelectedGradientEnd { get { return sel; } }
        public override Color MenuItemPressedGradientBegin { get { return sel; } }
        public override Color MenuItemPressedGradientMiddle { get { return sel; } }
        public override Color MenuItemPressedGradientEnd { get { return sel; } }
        public override Color SeparatorDark { get { return Tema.CardBorda; } }
        public override Color SeparatorLight { get { return Tema.CardBorda; } }
        public override Color CheckBackground { get { return Tema.Destaque; } }
        public override Color CheckSelectedBackground { get { return Tema.Destaque; } }
        public override Color CheckPressedBackground { get { return Tema.Destaque; } }
    }

    public class RendererEscuro : ToolStripProfessionalRenderer
    {
        public RendererEscuro() : base(new CoresMenuEscuro()) { RoundedEdges = false; }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Tema.TextoPrincipal : Tema.TextoSecundario;
            base.OnRenderItemText(e);
        }
    }

    // ------------------------------------------------------------------
    //  DOAÇÃO
    // ------------------------------------------------------------------
    internal static class Doacao
    {
        // >>>>>>  PREENCHA ANTES DE COMPILAR  <<<<<<
        public const string PixChave = "SUA-CHAVE-PIX-AQUI";   // e-mail, CPF/CNPJ, celular (+5554999999999) ou chave aleatória
        public const string PixNome = "SEU NOME";              // favorecido (até 25 letras, sem acento)
        public const string PixCidade = "SUA CIDADE";          // cidade (até 15 letras, sem acento)
        public const string LinkApoio = "https://github.com/sponsors/dwsdjavan-lab";                    // opcional: PayPal.me, Ko-fi, Apoia.se, Mercado Pago...

        // Moeda virtual: endereço público para receber USDC / USDT na rede Polygon.
        // Deixe "" para esconder a opção.
        public const string CriptoEndereco = "0x7Ced54c2C170fe34BbBcd7B9d9fe3ab47a5BAc90";
        public const string CriptoRede = "Polygon";

        // Aniversário do criador do app: a mensagem aparece todos os anos nesta data
        public const int AniversarioDia = 23;
        public const int AniversarioMes = 12;

        public static bool CriptoOk
        {
            get { return CriptoEndereco.Length == 42 && CriptoEndereco.StartsWith("0x"); }
        }

        public static bool PixOk
        {
            get { return PixChave.Length > 0 && !PixChave.StartsWith("SUA-"); }
        }
    }

    // Gera o código "Pix Copia e Cola" (BR Code estático) com CRC16 — cola direto no app do banco
    internal static class PixBR
    {
        private static string Campo(string id, string valor)
        {
            return id + valor.Length.ToString("00") + valor;
        }

        private static string Limpar(string t, int max)
        {
            string n = (t ?? "").Normalize(System.Text.NormalizationForm.FormD);
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            foreach (char c in n)
            {
                if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
                if (c < 32 || c > 126) continue;
                sb.Append(char.ToUpperInvariant(c));
            }
            string r = sb.ToString().Trim();
            if (r.Length == 0) r = "APOIO";
            return r.Length > max ? r.Substring(0, max) : r;
        }

        public static string Gerar(string chave, string nome, string cidade, double valor)
        {
            string conta = Campo("00", "br.gov.bcb.pix") + Campo("01", chave.Trim());
            string p = Campo("00", "01") + Campo("01", "11") + Campo("26", conta) + Campo("52", "0000") + Campo("53", "986");
            if (valor > 0)
                p += Campo("54", valor.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
            p += Campo("58", "BR") + Campo("59", Limpar(nome, 25)) + Campo("60", Limpar(cidade, 15)) + Campo("62", Campo("05", "***"));
            p += "6304";
            return p + Crc16(p);
        }

        private static string Crc16(string s)
        {
            int crc = 0xFFFF;
            foreach (byte b in System.Text.Encoding.ASCII.GetBytes(s))
            {
                crc ^= b << 8;
                for (int i = 0; i < 8; i++)
                    crc = (crc & 0x8000) != 0 ? ((crc << 1) ^ 0x1021) : (crc << 1);
                crc &= 0xFFFF;
            }
            return crc.ToString("X4");
        }
    }

    // Botão arredondado (primário rosa, secundário escuro ou "chip" selecionável)
    public class BotaoAcao : Control
    {
        public bool Primario;
        public bool Selecionado;
        public Font FonteAlternativa;
        private bool hover;
        private readonly Font fonte;

        public BotaoAcao()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            TabStop = false;
            fonte = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Tema.Fundo);

            Color fundo, borda, texto;
            if (Primario || Selecionado)
            {
                fundo = hover ? Color.FromArgb(251, 86, 114) : Color.FromArgb(244, 63, 94);
                borda = fundo;
                texto = Color.White;
            }
            else
            {
                fundo = hover ? Color.FromArgb(44, 50, 64) : Tema.Card;
                borda = Tema.CardBorda;
                texto = Tema.TextoPrincipal;
            }

            using (GraphicsPath p = Tema.Arredondado(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Tema.S(8)))
            using (SolidBrush b = new SolidBrush(fundo))
            using (Pen pen = new Pen(borda))
            {
                g.FillPath(b, p);
                g.DrawPath(pen, p);
            }

            TextRenderer.DrawText(g, Text, FonteAlternativa ?? fonte, ClientRectangle, texto,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) fonte.Dispose();
            base.Dispose(disposing);
        }
    }

    // Tela "Apoie o projeto" com coração pulsando, valores sugeridos e Pix copia-e-cola
    public class TelaDoacao : Form
    {
        private readonly Font fTitulo, fTexto, fPeq, fChave, fRot, fMono, fTag;
        private readonly BotaoAcao btnChave, btnCopia;
        // abas internas: Pix, Cripto e GitHub (só as que estiverem configuradas)
        private const int ABA_PIX = 0, ABA_CRIPTO = 1, ABA_GITHUB = 2;
        private readonly List<int> abas = new List<int>();
        private readonly List<BotaoAcao> botoesAbas = new List<BotaoAcao>();
        private int modo;
        private readonly BotaoAcao[] chips;
        private readonly double[] valores = new double[] { 0, 5, 10, 20, 50 };
        private readonly BotaoIcone btnFechar;
        private readonly System.Windows.Forms.Timer tAviso = new System.Windows.Forms.Timer();
        private readonly System.Windows.Forms.Timer tPulso = new System.Windows.Forms.Timer();
        private readonly int W;
        private readonly Rectangle rCoracao;
        private readonly int yTitulo, yTexto, yAbas, yChipsRot, yCard, hCard, yAviso, yRodape;
        private double valorSel = 0;
        private string aviso = "";
        private Color avisoCor = Tema.Verde;
        private double fase = 0;
        private bool cantosDwm;
        private readonly bool aniversario;

        public TelaDoacao(bool aniversario, int largura)
        {
            this.aniversario = aniversario;
            this.AutoScaleMode = AutoScaleMode.None;
            this.Text = I18n.T("Apoie o projeto");
            this.Icon = Tema.CriarIconeApp();
            this.FormBorderStyle = FormBorderStyle.None;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.ShowInTaskbar = false;
            this.TopMost = true;
            this.BackColor = Tema.Fundo;
            this.DoubleBuffered = true;
            this.KeyPreview = true;

            fTitulo = new Font("Segoe UI", 15f, FontStyle.Bold);
            fTexto = new Font("Segoe UI", 9.5f);
            fPeq = new Font("Segoe UI", 8.5f);
            fChave = new Font("Segoe UI", 11f, FontStyle.Bold);
            fRot = new Font("Segoe UI", 7.5f, FontStyle.Bold);
            fMono = new Font("Consolas", 10.5f, FontStyle.Bold);
            fTag = new Font("Segoe UI", 9.5f, FontStyle.Bold);

            W = largura;
            int mg = Tema.S(30);
            int cw = W - mg * 2;
            int y = Tema.S(22);

            rCoracao = new Rectangle((W - Tema.S(84)) / 2, y, Tema.S(84), Tema.S(76));
            y += Tema.S(76) + Tema.S(20);
            yTitulo = y; y += Tema.S(32);
            yTexto = y; y += Tema.S(68);

            if (Doacao.PixOk) abas.Add(ABA_PIX);
            if (Doacao.CriptoOk) abas.Add(ABA_CRIPTO);
            if (Doacao.LinkApoio.Length > 0) abas.Add(ABA_GITHUB);
            modo = abas.Count > 0 ? abas[0] : ABA_PIX;
            yAbas = y;
            if (abas.Count > 1)
            {
                int gAba = Tema.S(8);
                int wAba = (cw - gAba * (abas.Count - 1)) / abas.Count;
                for (int i = 0; i < abas.Count; i++)
                {
                    int aba = abas[i];
                    BotaoAcao b = new BotaoAcao();
                    b.Text = aba == ABA_PIX ? "Pix" : (aba == ABA_CRIPTO ? I18n.T("Cripto") : "GitHub");
                    b.SetBounds(mg + i * (wAba + gAba), y, wAba, Tema.S(32));
                    b.Click += delegate { SelecionarModo(aba); };
                    botoesAbas.Add(b);
                    this.Controls.Add(b);
                }
                y += Tema.S(32) + Tema.S(14);
            }

            yChipsRot = y; y += Tema.S(20);

            chips = new BotaoAcao[valores.Length];
            int gap = Tema.S(8);
            int wChip = (cw - gap * (valores.Length - 1)) / valores.Length;
            for (int i = 0; i < valores.Length; i++)
            {
                BotaoAcao b = new BotaoAcao();
                b.Text = valores[i] <= 0 ? I18n.T("Livre") : "R$ " + valores[i].ToString("0");
                b.Selecionado = (i == 0);
                b.SetBounds(mg + i * (wChip + gap), y, wChip, Tema.S(32));
                int idx = i;
                b.Click += delegate { SelecionarValor(idx); };
                chips[i] = b;
                this.Controls.Add(b);
            }
            y += Tema.S(32) + Tema.S(18);

            yCard = y; hCard = Tema.S(80);
            y += hCard + Tema.S(14);

            btnChave = NovoBotao(I18n.T("Copiar chave Pix"), true, mg, y, cw);
            btnChave.Click += delegate { AcaoPrincipal(); };
            y += Tema.S(38) + Tema.S(8);

            btnCopia = NovoBotao(I18n.T("Copiar Pix Copia e Cola"), false, mg, y, cw);
            btnCopia.Click += delegate { AcaoSecundaria(); };
            y += Tema.S(38) + Tema.S(8);

            yAviso = y + Tema.S(2);
            y += Tema.S(26);
            yRodape = y;
            y += Tema.S(30);

            this.ClientSize = new Size(W, y);

            btnFechar = new BotaoIcone("\uE72B", "\u2190");
            btnFechar.CorFundo = Tema.Fundo;
            btnFechar.CorHover = Tema.CardBorda;
            btnFechar.CorIconeHover = Color.White;
            btnFechar.SetBounds(W - Tema.S(44), 0, Tema.S(44), Tema.S(36));
            btnFechar.Click += delegate { Close(); };
            this.Controls.Add(btnFechar);

            tAviso.Tick += delegate { tAviso.Stop(); aviso = ""; InvalidarAviso(); };

            tPulso.Interval = 45;
            tPulso.Tick += delegate
            {
                fase += 0.22;
                Invalidate(Rectangle.Inflate(rCoracao, Tema.S(40), Tema.S(24)));
            };
            tPulso.Start();

            this.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) Close();
            };
            this.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left && this.TopLevel)
                {
                    Nativo.ReleaseCapture();
                    Nativo.SendMessage(this.Handle, Nativo.WM_NCLBUTTONDOWN, new IntPtr(Nativo.HTCAPTION), IntPtr.Zero);
                }
            };

            SelecionarModo(modo);
        }

        private BotaoAcao NovoBotao(string texto, bool primario, int x, int y, int w)
        {
            BotaoAcao b = new BotaoAcao();
            b.Text = texto;
            b.Primario = primario;
            b.SetBounds(x, y, w, Tema.S(38));
            this.Controls.Add(b);
            return b;
        }

        // ---------- ações ----------
        private void SelecionarModo(int novo)
        {
            modo = novo;
            for (int i = 0; i < botoesAbas.Count; i++)
            {
                botoesAbas[i].Selecionado = (abas[i] == modo);
                botoesAbas[i].Invalidate();
            }
            for (int i = 0; i < chips.Length; i++) chips[i].Visible = (modo == ABA_PIX);
            if (modo == ABA_GITHUB)
            {
                btnChave.Text = I18n.T("Abrir GitHub Sponsors");
                btnCopia.Text = I18n.T("Copiar link");
            }
            else if (modo == ABA_CRIPTO)
            {
                btnChave.Text = I18n.T("Copiar endereço (") + Doacao.CriptoRede + ")";
                btnCopia.Text = I18n.T("Ver na PolygonScan");
            }
            else
            {
                btnChave.Text = I18n.T("Copiar chave Pix");
                btnCopia.Text = I18n.T("Copiar Pix Copia e Cola");
            }
            btnChave.Invalidate();
            btnCopia.Invalidate();
            aviso = "";
            tAviso.Stop();
            Invalidate();
        }

        private void AcaoPrincipal()
        {
            if (modo == ABA_GITHUB) AbrirUrl(Doacao.LinkApoio);
            else CopiarChave();
        }

        private void AcaoSecundaria()
        {
            if (modo == ABA_GITHUB) Copiar(Doacao.LinkApoio, I18n.T("Link copiado!"));
            else CopiarPixCopiaECola();
        }

        private void SelecionarValor(int idx)
        {
            valorSel = valores[idx];
            for (int i = 0; i < chips.Length; i++)
            {
                chips[i].Selecionado = (i == idx);
                chips[i].Invalidate();
            }
        }

        private void Avisar(string msg, bool ok)
        {
            aviso = msg;
            avisoCor = ok ? Tema.Verde : Tema.Amarelo;
            InvalidarAviso();
            tAviso.Stop();
            tAviso.Interval = 4000;
            tAviso.Start();
        }

        private void InvalidarAviso()
        {
            Invalidate(new Rectangle(0, yAviso, W, Tema.S(24)));
        }

        private void Copiar(string texto, string msg)
        {
            try
            {
                Clipboard.SetDataObject(texto, true);
                Avisar(msg, true);
            }
            catch
            {
                Avisar(I18n.T("Não foi possível copiar. Tente novamente."), false);
            }
        }

        private void CopiarChave()
        {
            if (modo == ABA_CRIPTO)
            {
                Copiar(Doacao.CriptoEndereco, I18n.T("Endereço copiado! Use a rede ") + Doacao.CriptoRede + I18n.T(" e envie USDC ou USDT."));
                return;
            }
            if (!Doacao.PixOk) { Avisar(I18n.T("Defina a chave Pix na classe Doacao e recompile."), false); return; }
            Copiar(Doacao.PixChave, I18n.T("Chave Pix copiada! Cole no app do seu banco."));
        }

        private void CopiarPixCopiaECola()
        {
            if (modo == ABA_CRIPTO)
            {
                AbrirUrl("https://polygonscan.com/address/" + Doacao.CriptoEndereco);
                return;
            }
            if (!Doacao.PixOk) { Avisar(I18n.T("Defina a chave Pix na classe Doacao e recompile."), false); return; }
            string codigo = PixBR.Gerar(Doacao.PixChave, Doacao.PixNome, Doacao.PixCidade, valorSel);
            string msg = valorSel > 0
                ? I18n.T("Pix Copia e Cola de R$ ") + valorSel.ToString("0") + I18n.T(" copiado!")
                : I18n.T("Pix Copia e Cola copiado! Escolha o valor no seu banco.");
            Copiar(codigo, msg);
        }

        private void AbrirUrl(string url)
        {
            try
            {
                if (!url.StartsWith("http://") && !url.StartsWith("https://")) return;
                System.Diagnostics.ProcessStartInfo psi = new System.Diagnostics.ProcessStartInfo(url);
                psi.UseShellExecute = true;
                System.Diagnostics.Process.Start(psi);
            }
            catch { Avisar(I18n.T("Não foi possível abrir o link."), false); }
        }

        // ---------- janela ----------
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (TopLevel) cantosDwm = Nativo.EstiloModerno(Handle, Tema.CardBorda);
            AtualizarRegiao();
        }

        private void AtualizarRegiao()
        {
            if (cantosDwm || !IsHandleCreated || !TopLevel) return;
            using (GraphicsPath p = Tema.Arredondado(new RectangleF(0, 0, Width, Height), Tema.S(12)))
            {
                Region antigo = this.Region;
                this.Region = new Region(p);
                if (antigo != null) antigo.Dispose();
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            AtualizarRegiao();
        }

        // ---------- desenho ----------
        private static GraphicsPath Coracao(RectangleF r)
        {
            float w = r.Width, h = r.Height, x = r.X, y = r.Y;
            PointF ponta = new PointF(x + w / 2f, y + h);
            GraphicsPath p = new GraphicsPath();
            p.AddBezier(ponta, new PointF(x - w * 0.15f, y + h * 0.55f), new PointF(x + w * 0.05f, y - h * 0.10f), new PointF(x + w / 2f, y + h * 0.28f));
            p.AddBezier(new PointF(x + w / 2f, y + h * 0.28f), new PointF(x + w * 0.95f, y - h * 0.10f), new PointF(x + w * 1.15f, y + h * 0.55f), ponta);
            p.CloseFigure();
            return p;
        }

        private void DesenharTag(Graphics g, int x, int y, int w, int h, string texto, Color cor)
        {
            using (GraphicsPath p = Tema.Arredondado(new RectangleF(x + 0.5f, y + 0.5f, w - 1f, h - 1f), Tema.S(8)))
            using (SolidBrush b = new SolidBrush(Color.FromArgb(28, cor)))
            using (Pen pen = new Pen(Color.FromArgb(150, cor)))
            {
                g.FillPath(b, p);
                g.DrawPath(pen, p);
            }
            Tema.Texto(g, texto, fTag, Tema.TextoPrincipal, x, y, w, h, Tema.Centro);
        }

        private void DesenharInfoCripto(Graphics g, int mg, int cw)
        {
            Tema.Texto(g, I18n.T("MOEDAS ACEITAS E REDE"), fRot, Tema.TextoSecundario, mg, yChipsRot, cw, Tema.S(16), Tema.Esq);
            int gap = Tema.S(8);
            int w1 = Tema.S(74);
            int w2 = Tema.S(74);
            int w3 = cw - w1 - w2 - gap * 2;
            int ty = yChipsRot + Tema.S(20);
            int th = Tema.S(32);
            DesenharTag(g, mg, ty, w1, th, "USDC", Color.FromArgb(56, 140, 230));
            DesenharTag(g, mg + w1 + gap, ty, w2, th, "USDT", Color.FromArgb(38, 190, 140));
            DesenharTag(g, mg + w1 + w2 + gap * 2, ty, w3, th, I18n.T("Rede ") + Doacao.CriptoRede, Color.FromArgb(160, 110, 245));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int mg = Tema.S(30);
            int cw = W - mg * 2;

            // coração pulsando com brilho
            double escala = 1.0 + 0.07 * Math.Max(0.0, Math.Sin(fase));
            float cx = rCoracao.X + rCoracao.Width / 2f;
            float cy = rCoracao.Y + rCoracao.Height / 2f;
            float hw = (float)(rCoracao.Width * escala);
            float hh = (float)(rCoracao.Height * escala);
            RectangleF rc = new RectangleF(cx - hw / 2f, cy - hh / 2f, hw, hh);

            using (GraphicsPath glow = new GraphicsPath())
            {
                glow.AddEllipse(cx - hw * 0.85f, cy - hw * 0.85f, hw * 1.7f, hw * 1.7f);
                using (PathGradientBrush pg = new PathGradientBrush(glow))
                {
                    pg.CenterColor = Color.FromArgb(70, 244, 63, 94);
                    pg.SurroundColors = new Color[] { Color.FromArgb(0, 244, 63, 94) };
                    g.FillPath(pg, glow);
                }
            }
            using (GraphicsPath c = Coracao(rc))
            using (LinearGradientBrush b = new LinearGradientBrush(rc, Color.FromArgb(251, 113, 133), Color.FromArgb(225, 29, 72), 90f))
                g.FillPath(b, c);
            using (GraphicsPath brilho = new GraphicsPath())
            using (SolidBrush sb = new SolidBrush(Color.FromArgb(90, 255, 255, 255)))
            {
                brilho.AddEllipse(rc.X + rc.Width * 0.18f, rc.Y + rc.Height * 0.20f, rc.Width * 0.16f, rc.Height * 0.12f);
                g.FillPath(sb, brilho);
            }

            Tema.Texto(g, aniversario ? I18n.T("Hoje é dia de aniversário!") : I18n.T("Gostou do System Monitor?"), fTitulo, Tema.TextoPrincipal, mg, yTitulo, cw, Tema.S(30), Tema.Centro);
            TextRenderer.DrawText(g,
                aniversario
                    ? I18n.T("Neste 23 de dezembro, o criador deste app faz aniversário. Que tal presentear com uma doação solidária? Qualquer valor é bem-vindo. \u2764")
                    : I18n.T("Este aplicativo é feito com carinho e recebe melhorias com frequência. Se ele ajuda no seu dia a dia, considere apoiar o projeto com qualquer valor. \u2764"),
                fTexto, new Rectangle(mg, yTexto, cw, Tema.S(64)), Tema.TextoSecundario,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

            if (modo == ABA_PIX)
                Tema.Texto(g, I18n.T("VALOR DA DOAÇÃO (OPCIONAL)"), fRot, Tema.TextoSecundario, mg, yChipsRot, cw, Tema.S(16), Tema.Esq);
            else if (modo == ABA_GITHUB)
            {
                Tema.Texto(g, I18n.T("APOIO PELO GITHUB"), fRot, Tema.TextoSecundario, mg, yChipsRot, cw, Tema.S(16), Tema.Esq);
                int meio = (cw - Tema.S(8)) / 2;
                DesenharTag(g, mg, yChipsRot + Tema.S(20), meio, Tema.S(32), "GitHub Sponsors", Color.FromArgb(244, 114, 182));
                DesenharTag(g, mg + meio + Tema.S(8), yChipsRot + Tema.S(20), cw - meio - Tema.S(8), Tema.S(32), I18n.T("Cartão internacional"), Color.FromArgb(56, 140, 230));
            }
            else
                DesenharInfoCripto(g, mg, cw);

            // cartão do Pix
            using (GraphicsPath p = Tema.Arredondado(new RectangleF(mg + 0.5f, yCard + 0.5f, cw - 1f, hCard - 1f), Tema.S(10)))
            using (SolidBrush bc = new SolidBrush(Tema.Card))
            using (Pen pc = new Pen(Tema.CardBorda))
            {
                g.FillPath(bc, p);
                g.DrawPath(pc, p);
            }
            int ix = mg + Tema.S(14);
            int iw = cw - Tema.S(28);
            if (modo == ABA_GITHUB)
            {
                Tema.Texto(g, I18n.T("PÁGINA DE APOIO"), fRot, Color.FromArgb(244, 114, 182), ix, yCard + Tema.S(10), iw, Tema.S(14), Tema.Esq);
                string pagina = Doacao.LinkApoio.Replace("https://", "");
                int corte = pagina.LastIndexOf('/') + 1;
                Tema.Texto(g, pagina.Substring(0, corte), fMono, Tema.TextoPrincipal, ix, yCard + Tema.S(28), iw, Tema.S(20), Tema.Esq);
                Tema.Texto(g, pagina.Substring(corte), fMono, Tema.TextoPrincipal, ix, yCard + Tema.S(48), iw, Tema.S(20), Tema.Esq);
            }
            else if (modo == ABA_PIX)
            {
                Tema.Texto(g, I18n.T("CHAVE PIX"), fRot, Color.FromArgb(244, 114, 182), ix, yCard + Tema.S(10), iw, Tema.S(14), Tema.Esq);
                Tema.Texto(g, Doacao.PixOk ? Doacao.PixChave : I18n.T("Chave Pix não configurada"), fChave,
                    Doacao.PixOk ? Tema.TextoPrincipal : Tema.Amarelo, ix, yCard + Tema.S(28), iw, Tema.S(26), Tema.Esq);
                Tema.Texto(g, Doacao.PixOk ? I18n.T("Favorecido: ") + Doacao.PixNome : I18n.T("Edite a classe Doacao no código e recompile."),
                    fPeq, Tema.TextoSecundario, ix, yCard + Tema.S(56), iw, Tema.S(16), Tema.Esq);
            }
            else
            {
                string end = Doacao.CriptoEndereco;
                Tema.Texto(g, I18n.T("ENDEREÇO \u00B7 REDE ") + Doacao.CriptoRede.ToUpperInvariant(), fRot, Color.FromArgb(244, 114, 182),
                    ix, yCard + Tema.S(10), iw, Tema.S(14), Tema.Esq);
                Tema.Texto(g, end.Substring(0, 21), fMono, Tema.TextoPrincipal, ix, yCard + Tema.S(28), iw, Tema.S(20), Tema.Esq);
                Tema.Texto(g, end.Substring(21), fMono, Tema.TextoPrincipal, ix, yCard + Tema.S(48), iw, Tema.S(20), Tema.Esq);
            }

            if (aviso.Length > 0)
                Tema.Texto(g, aviso, fPeq, avisoCor, 0, yAviso, W, Tema.S(22), Tema.Centro);
            else if (modo == ABA_CRIPTO)
                Tema.Texto(g, I18n.T("Envie somente USDC ou USDT pela rede ") + Doacao.CriptoRede + ".", fPeq, Tema.Amarelo, 0, yAviso, W, Tema.S(22), Tema.Centro);

            Tema.Texto(g, I18n.T("Obrigado por apoiar o projeto! \u2764"), fPeq, Color.FromArgb(244, 114, 182), 0, yRodape, W, Tema.S(22), Tema.Centro);

            if (TopLevel)
                using (Pen borda = new Pen(Tema.CardBorda))
                g.DrawRectangle(borda, 0, 0, Width - 1, Height - 1);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                tPulso.Stop(); tPulso.Dispose();
                tAviso.Stop(); tAviso.Dispose();
                fTitulo.Dispose(); fTexto.Dispose(); fPeq.Dispose(); fChave.Dispose(); fRot.Dispose(); fMono.Dispose(); fTag.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // ------------------------------------------------------------------
    //  INFORMAÇÕES DO SISTEMA (estilo CPU-Z)
    //  Lê o que o Windows expõe via WMI, sem driver e sem administrador.
    // ------------------------------------------------------------------
    public class LinhaInfo
    {
        public string Rotulo;
        public string Valor;
        public LinhaInfo(string rotulo, string valor) { Rotulo = rotulo; Valor = valor; }
    }

    public class GrupoInfo
    {
        public string Titulo;
        public List<LinhaInfo> Linhas = new List<LinhaInfo>();
        public GrupoInfo(string titulo) { Titulo = titulo; }

        // ignora valores vazios (campos que o Windows não informa)
        public GrupoInfo Add(string rotulo, string valor)
        {
            if (!string.IsNullOrEmpty(valor)) Linhas.Add(new LinhaInfo(rotulo, valor));
            return this;
        }
    }

    public class DadosInfo
    {
        public List<GrupoInfo> Cpu = new List<GrupoInfo>();
        public List<GrupoInfo> Placa = new List<GrupoInfo>();
        public List<GrupoInfo> Memoria = new List<GrupoInfo>();
        public List<GrupoInfo> Graficos = new List<GrupoInfo>();
        public List<GrupoInfo> Sistema = new List<GrupoInfo>();
    }

    internal static class ColetorInfo
    {
        private static string Txt(ManagementBaseObject o, string campo)
        {
            try { object v = o[campo]; return v == null ? "" : v.ToString().Trim(); }
            catch { return ""; }
        }

        private static long Num(ManagementBaseObject o, string campo)
        {
            try { object v = o[campo]; return v == null ? 0 : Convert.ToInt64(v); }
            catch { return 0; }
        }

        private static string Data(string wmi, string formato)
        {
            try
            {
                if (string.IsNullOrEmpty(wmi) || wmi.Length < 8) return "";
                return ManagementDateTimeConverter.ToDateTime(wmi).ToString(formato);
            }
            catch { return ""; }
        }

        private static string Bytes(long b)
        {
            if (b <= 0) return "";
            if (b >= 1073741824L) return (b / 1073741824.0).ToString("0.##") + " GB";
            return (b / 1048576.0).ToString("0") + " MB";
        }

        private static string Limpar(string t)
        {
            if (t == null) return "";
            t = t.Replace("(R)", "").Replace("(TM)", "").Replace("(tm)", "").Replace("(r)", "");
            while (t.Contains("  ")) t = t.Replace("  ", " ");
            return t.Trim();
        }

        private static void Cada(string wql, Action<ManagementBaseObject> acao)
        {
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(wql))
                using (ManagementObjectCollection col = s.Get())
                {
                    foreach (ManagementBaseObject o in col)
                    {
                        try { acao(o); }
                        catch { }
                        finally { o.Dispose(); }
                    }
                }
            }
            catch { }
        }

        private static void Juntar(List<GrupoInfo> lista, GrupoInfo g)
        {
            if (g.Linhas.Count > 0) lista.Add(g);
        }

        public static DadosInfo Coletar()
        {
            DadosInfo d = new DadosInfo();
            try { ColetarCpu(d); } catch { }
            try { ColetarPlaca(d); } catch { }
            try { ColetarMemoria(d); } catch { }
            try { ColetarGraficos(d); } catch { }
            try { ColetarSistema(d); } catch { }
            return d;
        }

        private static void ColetarCpu(DadosInfo d)
        {
            GrupoInfo gp = new GrupoInfo(I18n.T("PROCESSADOR"));
            GrupoInfo gc = new GrupoInfo(I18n.T("CLOCKS"));
            GrupoInfo gh = new GrupoInfo(I18n.T("CACHE"));
            bool primeiro = true;

            Cada("SELECT * FROM Win32_Processor", delegate(ManagementBaseObject o)
            {
                if (!primeiro) return;
                primeiro = false;

                gp.Add(I18n.T("Nome"), Limpar(Txt(o, "Name")));
                gp.Add(I18n.T("Fabricante"), Txt(o, "Manufacturer"));
                gp.Add(I18n.T("Soquete"), Txt(o, "SocketDesignation"));
                gp.Add(I18n.T("Especificação"), Txt(o, "Description"));
                long ad = Num(o, "AddressWidth");
                if (ad > 0) gp.Add(I18n.T("Arquitetura"), ad + " bits");
                long nucleos = Num(o, "NumberOfCores");
                long threads = Num(o, "NumberOfLogicalProcessors");
                if (nucleos > 0) gp.Add(I18n.T("Núcleos / threads"), nucleos + " / " + threads);

                long atual = Num(o, "CurrentClockSpeed");
                long nominal = Num(o, "MaxClockSpeed");
                long ext = Num(o, "ExtClock");
                if (atual > 0) gc.Add(I18n.T("Frequência atual"), atual + " MHz");
                if (nominal > 0) gc.Add(I18n.T("Frequência nominal"), nominal + " MHz");
                if (ext > 0)
                {
                    gc.Add(I18n.T("Barramento (FSB / BCLK)"), ext + " MHz");
                    if (nominal > 0) gc.Add(I18n.T("Multiplicador (máx.)"), "x" + (nominal / (double)ext).ToString("0.0"));
                }

                long l2 = Num(o, "L2CacheSize");
                long l3 = Num(o, "L3CacheSize");
                if (l2 > 0) gh.Add(I18n.T("Nível 2 (L2)"), l2 + " KB");
                if (l3 > 0) gh.Add(I18n.T("Nível 3 (L3)"), l3 + " KB");
            });

            Juntar(d.Cpu, gp);
            Juntar(d.Cpu, gc);
            Juntar(d.Cpu, gh);

            // conjuntos de instruções (perguntando à própria CPU, via Windows)
            GrupoInfo gi = new GrupoInfo(I18n.T("INSTRUÇÕES E RECURSOS"));
            string[] nomes = new string[] { "MMX", "SSE", "SSE2", "SSE3", "SSSE3", "SSE4.1", "SSE4.2", "AVX", "AVX2", "AVX-512" };
            uint[] ids = new uint[] { 3, 6, 10, 13, 36, 37, 38, 39, 40, 41 };
            List<string> ok = new List<string>();
            for (int i = 0; i < ids.Length; i++)
            {
                try { if (Nativo.IsProcessorFeaturePresent(ids[i])) ok.Add(nomes[i]); }
                catch { }
            }
            gi.Add(I18n.T("Conjuntos"), string.Join(", ", ok.ToArray()));
            try
            {
                gi.Add(I18n.T("Proteção NX"), Nativo.IsProcessorFeaturePresent(12) ? I18n.T("Sim") : I18n.T("Não"));
                gi.Add(I18n.T("Virtualização"), Nativo.IsProcessorFeaturePresent(21) ? I18n.T("Habilitada no firmware") : I18n.T("Desabilitada ou não suportada"));
            }
            catch { }
            Juntar(d.Cpu, gi);
        }

        private static void ColetarPlaca(DadosInfo d)
        {
            GrupoInfo gb = new GrupoInfo(I18n.T("PLACA-MÃE"));
            Cada("SELECT * FROM Win32_BaseBoard", delegate(ManagementBaseObject o)
            {
                gb.Add(I18n.T("Fabricante"), Txt(o, "Manufacturer"));
                gb.Add(I18n.T("Modelo"), Txt(o, "Product"));
                gb.Add(I18n.T("Versão"), Txt(o, "Version"));
            });
            Juntar(d.Placa, gb);

            GrupoInfo gbios = new GrupoInfo("BIOS");
            Cada("SELECT * FROM Win32_BIOS", delegate(ManagementBaseObject o)
            {
                gbios.Add(I18n.T("Fabricante"), Txt(o, "Manufacturer"));
                gbios.Add(I18n.T("Versão"), Txt(o, "SMBIOSBIOSVersion"));
                gbios.Add(I18n.T("Data"), Data(Txt(o, "ReleaseDate"), "dd/MM/yyyy"));
                long mj = Num(o, "SMBIOSMajorVersion");
                long mn = Num(o, "SMBIOSMinorVersion");
                if (mj > 0) gbios.Add("SMBIOS", mj + "." + mn);
            });
            Juntar(d.Placa, gbios);

            GrupoInfo gs = new GrupoInfo(I18n.T("COMPUTADOR"));
            Cada("SELECT * FROM Win32_ComputerSystem", delegate(ManagementBaseObject o)
            {
                gs.Add(I18n.T("Fabricante"), Txt(o, "Manufacturer"));
                gs.Add(I18n.T("Modelo"), Txt(o, "Model"));
            });
            Juntar(d.Placa, gs);
        }

        private static string TipoMemoria(ManagementBaseObject o)
        {
            long smb = Num(o, "SMBIOSMemoryType");
            switch (smb)
            {
                case 18: return "DDR";
                case 19: return "DDR2";
                case 20: return "DDR2 FB-DIMM";
                case 24: return "DDR3";
                case 26: return "DDR4";
                case 27: return "LPDDR";
                case 28: return "LPDDR2";
                case 29: return "LPDDR3";
                case 30: return "LPDDR4";
                case 34: return "DDR5";
                case 35: return "LPDDR5";
            }
            long mt = Num(o, "MemoryType");
            switch (mt)
            {
                case 20: return "DDR";
                case 21: return "DDR2";
                case 22: return "DDR2 FB-DIMM";
                case 24: return "DDR3";
                case 26: return "DDR4";
            }
            return "";
        }

        private static void ColetarMemoria(DadosInfo d)
        {
            GrupoInfo g = new GrupoInfo(I18n.T("MEMÓRIA INSTALADA"));
            List<GrupoInfo> modulos = new List<GrupoInfo>();
            int idx = 0;
            long total = 0;
            long velocidade = 0;
            string tipo = "";

            Cada("SELECT * FROM Win32_PhysicalMemory", delegate(ManagementBaseObject o)
            {
                idx++;
                long cap = Num(o, "Capacity");
                total += cap;
                string t = TipoMemoria(o);
                if (tipo.Length == 0) tipo = t;
                long spd = Num(o, "Speed");
                if (velocidade == 0) velocidade = spd;

                string slot = Txt(o, "DeviceLocator");
                GrupoInfo m = new GrupoInfo(I18n.T("MÓDULO ") + idx + (slot.Length > 0 ? "  \u00B7  " + slot : ""));
                m.Add(I18n.T("Capacidade"), Bytes(cap));
                m.Add(I18n.T("Fabricante"), Txt(o, "Manufacturer"));
                m.Add("Part number", Txt(o, "PartNumber"));
                if (spd > 0) m.Add(I18n.T("Velocidade"), spd + " MT/s");
                long larg = Num(o, "DataWidth");
                if (larg > 0) m.Add(I18n.T("Largura de dados"), larg + " bits");
                modulos.Add(m);
            });

            g.Add(I18n.T("Tipo"), tipo);
            g.Add(I18n.T("Capacidade total"), Bytes(total));
            if (idx > 0) g.Add(I18n.T("Módulos instalados"), idx.ToString());
            if (velocidade > 0)
            {
                g.Add(I18n.T("Velocidade (efetiva)"), velocidade + " MT/s");
                string prefixo = tipo == "DDR2" ? "PC2-" : (tipo == "DDR3" ? "PC3-" : (tipo == "DDR4" ? "PC4-" : (tipo == "DDR5" ? "PC5-" : "")));
                if (prefixo.Length > 0) g.Add(I18n.T("Padrão"), prefixo + (velocidade * 8));
            }
            Juntar(d.Memoria, g);
            foreach (GrupoInfo m in modulos) Juntar(d.Memoria, m);
        }

        private static void ColetarGraficos(DadosInfo d)
        {
            Cada("SELECT * FROM Win32_VideoController", delegate(ManagementBaseObject o)
            {
                GrupoInfo g = new GrupoInfo(I18n.T("PLACA DE VÍDEO"));
                g.Add(I18n.T("Nome"), Txt(o, "Name"));
                g.Add(I18n.T("Processador gráfico"), Txt(o, "VideoProcessor"));
                long ram = Num(o, "AdapterRAM");
                if (ram > 0) g.Add(I18n.T("Memória de vídeo"), ram >= 4290000000L ? I18n.T("4 GB ou mais") : Bytes(ram));
                g.Add(I18n.T("Driver"), Txt(o, "DriverVersion"));
                g.Add(I18n.T("Data do driver"), Data(Txt(o, "DriverDate"), "dd/MM/yyyy"));
                long h = Num(o, "CurrentHorizontalResolution");
                long v = Num(o, "CurrentVerticalResolution");
                long r = Num(o, "CurrentRefreshRate");
                if (h > 0) g.Add(I18n.T("Resolução atual"), h + " x " + v + (r > 0 ? " @ " + r + " Hz" : ""));
                Juntar(d.Graficos, g);
            });
        }

        private static void ColetarSistema(DadosInfo d)
        {
            GrupoInfo gw = new GrupoInfo("WINDOWS");
            Cada("SELECT * FROM Win32_OperatingSystem", delegate(ManagementBaseObject o)
            {
                gw.Add(I18n.T("Sistema"), Txt(o, "Caption"));
                string ver = Txt(o, "Version");
                string build = Txt(o, "BuildNumber");
                if (ver.Length > 0) gw.Add(I18n.T("Versão"), ver + (build.Length > 0 ? " (build " + build + ")" : ""));
                gw.Add(I18n.T("Arquitetura"), Txt(o, "OSArchitecture"));
                gw.Add(I18n.T("Instalado em"), Data(Txt(o, "InstallDate"), "dd/MM/yyyy"));
                try
                {
                    string boot = Txt(o, "LastBootUpTime");
                    if (boot.Length >= 8)
                    {
                        TimeSpan up = DateTime.Now - ManagementDateTimeConverter.ToDateTime(boot);
                        gw.Add(I18n.T("Ligado há"), (up.Days > 0 ? up.Days + " d " : "") + up.Hours + " h " + up.Minutes + " min");
                    }
                }
                catch { }
            });
            Juntar(d.Sistema, gw);

            GrupoInfo gd = new GrupoInfo(I18n.T("DISCOS"));
            Cada("SELECT * FROM Win32_DiskDrive", delegate(ManagementBaseObject o)
            {
                string modelo = Txt(o, "Model");
                if (modelo.Length == 0) modelo = I18n.T("Disco");
                string tam = Bytes(Num(o, "Size"));
                string itf = Txt(o, "InterfaceType");
                gd.Add(modelo, tam + (itf.Length > 0 ? "  \u00B7  " + itf : ""));
            });
            Juntar(d.Sistema, gd);

            GrupoInfo gu = new GrupoInfo(I18n.T("UNIDADES"));
            try
            {
                foreach (DriveInfo di in DriveInfo.GetDrives())
                {
                    try
                    {
                        if (di.DriveType != DriveType.Fixed || !di.IsReady) continue;
                        string nome = di.Name + (string.IsNullOrEmpty(di.VolumeLabel) ? "" : " (" + di.VolumeLabel + ")");
                        gu.Add(nome, Bytes(di.AvailableFreeSpace) + I18n.T(" livres de ") + Bytes(di.TotalSize));
                    }
                    catch { }
                }
            }
            catch { }
            Juntar(d.Sistema, gu);
        }
    }

    // Janela com abas CPU / Placa-mãe / Memória / Gráficos / Sistema
    public class TelaInfo : Form
    {
        private static DadosInfo cache;
        public static void LimparCache() { cache = null; }

        private DadosInfo info;
        private DadosHardware vivo;
        private int aba;
        private int scroll;
        private int alturaConteudo;
        private readonly string[] nomesAbas = new string[] { I18n.T("CPU"), I18n.T("Placa-mãe"), I18n.T("Memória"), I18n.T("Gráficos"), I18n.T("Sistema") };
        private readonly BotaoAcao[] botoesAbas;
        private readonly BotaoAcao btnCopiar;
        private readonly BotaoIcone btnFechar;
        private readonly PainelSuave pnl;
        private readonly Font fTitulo, fRot, fRotulo, fValor, fPeq;
        private readonly System.Windows.Forms.Timer tAviso = new System.Windows.Forms.Timer();
        private string aviso = "";
        private readonly int W, H;
        private bool cantosDwm;

        public TelaInfo(DadosHardware vivo, int largura, int altura)
        {
            this.vivo = vivo;
            this.info = cache;

            this.AutoScaleMode = AutoScaleMode.None;
            this.Text = I18n.T("Informações do sistema");
            this.Icon = Tema.CriarIconeApp();
            this.FormBorderStyle = FormBorderStyle.None;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.ShowInTaskbar = false;
            this.BackColor = Tema.Fundo;
            this.DoubleBuffered = true;
            this.KeyPreview = true;

            fTitulo = new Font("Segoe UI", 11f, FontStyle.Bold);
            fRot = new Font("Segoe UI", 7.5f, FontStyle.Bold);
            fRotulo = new Font("Segoe UI", 9f);
            fValor = new Font("Segoe UI", 9.5f);
            fPeq = new Font("Segoe UI", 8.5f);

            W = largura;
            H = altura;
            this.ClientSize = new Size(W, H);
            int mg = Tema.S(8);

            // abas
            botoesAbas = new BotaoAcao[nomesAbas.Length];
            int gap = Tema.S(4);
            int wAba = (W - mg * 2 - gap * (nomesAbas.Length - 1)) / nomesAbas.Length;
            for (int i = 0; i < nomesAbas.Length; i++)
            {
                BotaoAcao b = new BotaoAcao();
                b.Text = nomesAbas[i];
                b.FonteAlternativa = fRot;
                b.Selecionado = (i == 0);
                b.SetBounds(mg + i * (wAba + gap), Tema.S(52), wAba, Tema.S(32));
                int idx = i;
                b.Click += delegate { SelecionarAba(idx); };
                botoesAbas[i] = b;
                this.Controls.Add(b);
            }

            // área de conteúdo (rola com a roda do mouse)
            pnl = new PainelSuave();
            pnl.SetBounds(mg, Tema.S(96), W - mg * 2, H - Tema.S(96) - Tema.S(64));
            pnl.BackColor = Tema.Fundo;
            pnl.Paint += DesenharConteudo;
            this.Controls.Add(pnl);

            // rodapé
            btnCopiar = new BotaoAcao();
            btnCopiar.Text = I18n.T("Copiar relatório");
            btnCopiar.Primario = true;
            btnCopiar.SetBounds(mg, H - Tema.S(48), Tema.S(180), Tema.S(36));
            btnCopiar.Click += delegate { CopiarRelatorio(); };
            this.Controls.Add(btnCopiar);

            btnFechar = new BotaoIcone("\uE72B", "\u2190");
            btnFechar.CorFundo = Tema.Fundo;
            btnFechar.CorHover = Tema.CardBorda;
            btnFechar.CorIconeHover = Color.White;
            btnFechar.SetBounds(W - Tema.S(44), 0, Tema.S(44), Tema.S(40));
            btnFechar.Click += delegate { Close(); };
            this.Controls.Add(btnFechar);

            tAviso.Tick += delegate { tAviso.Stop(); aviso = ""; InvalidarRodape(); };

            this.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) Close();
            };
            this.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left && this.TopLevel)
                {
                    Nativo.ReleaseCapture();
                    Nativo.SendMessage(this.Handle, Nativo.WM_NCLBUTTONDOWN, new IntPtr(Nativo.HTCAPTION), IntPtr.Zero);
                }
            };
        }

        // chamado a cada leitura do hardware: atualiza clocks, uso e temperaturas na tela
        public void AtualizarVivo(DadosHardware d)
        {
            vivo = d;
            if (info != null && !IsDisposed) pnl.Invalidate();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            if (info != null) return;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                DadosInfo r = null;
                try { r = ColetorInfo.Coletar(); }
                catch { }
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        if (r == null) r = new DadosInfo();
                        cache = r;
                        info = r;
                        pnl.Invalidate();
                    }));
                }
                catch { }
            });
        }

        // ---------- conteúdo das abas ----------
        private List<GrupoInfo> Grupos(int a)
        {
            List<GrupoInfo> lista = new List<GrupoInfo>();
            if (info == null) return lista;

            switch (a)
            {
                case 0:
                    lista.AddRange(info.Cpu);
                    if (vivo != null)
                    {
                        GrupoInfo uso = new GrupoInfo(I18n.T("EM TEMPO REAL"));
                        uso.Add(I18n.T("Uso da CPU"), vivo.CpuUso + "%");
                        lista.Add(uso);
                    }
                    break;
                case 1:
                    lista.AddRange(info.Placa);
                    if (vivo != null && vivo.PlacaZonas.Count > 0)
                    {
                        GrupoInfo t = new GrupoInfo(I18n.T("TEMPERATURAS (ACPI)"));
                        foreach (KeyValuePair<string, double> z in vivo.PlacaZonas)
                            t.Add(z.Key, z.Value.ToString("F1") + " °C");
                        lista.Add(t);
                    }
                    break;
                case 2:
                    lista.AddRange(info.Memoria);
                    if (vivo != null && vivo.RamTotalGB > 0)
                    {
                        GrupoInfo m = new GrupoInfo(I18n.T("EM USO AGORA"));
                        m.Add(I18n.T("Memória"), string.Format(I18n.T("{0:F1} GB de {1:F1} GB ({2:F0}%)"), vivo.RamUsadaGB, vivo.RamTotalGB, vivo.RamPct));
                        lista.Add(m);
                    }
                    break;
                case 3:
                    lista.AddRange(info.Graficos);
                    if (vivo != null)
                    {
                        GrupoInfo gv = new GrupoInfo(I18n.T("EM TEMPO REAL"));
                        if (vivo.GpuTemp > 0 || vivo.GpuClockMHz > 0)
                        {
                            if (vivo.GpuClockMHz > 0) gv.Add(I18n.T("Clock do núcleo"), vivo.GpuClockMHz + " MHz");
                            if (vivo.GpuMemClockMHz > 0) gv.Add(I18n.T("Clock da memória"), vivo.GpuMemClockMHz + " MHz");
                            gv.Add(I18n.T("Uso da GPU"), vivo.GpuUsoPct + "%");
                            if (vivo.GpuTemp > 0) gv.Add(I18n.T("Temperatura"), vivo.GpuTemp.ToString("F1") + " °C");
                            gv.Add(I18n.T("Cooler"), vivo.GpuCoolerPct + "%");
                        }
                        else
                        {
                            gv.Add(I18n.T("Sensores"), string.IsNullOrEmpty(vivo.GpuStatusMsg) ? I18n.T("Aguardando leitura...") : I18n.T(vivo.GpuStatusMsg));
                        }
                        lista.Add(gv);
                    }
                    break;
                default:
                    lista.AddRange(info.Sistema);
                    break;
            }
            return lista;
        }

        private void SelecionarAba(int i)
        {
            aba = i;
            scroll = 0;
            for (int k = 0; k < botoesAbas.Length; k++)
            {
                botoesAbas[k].Selecionado = (k == i);
                botoesAbas[k].Invalidate();
            }
            pnl.Invalidate();
        }

        private string MontarRelatorio()
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.AppendLine(I18n.T("System Monitor - Informações do sistema"));
            sb.AppendLine(DateTime.Now.ToString("dd/MM/yyyy HH:mm"));
            for (int a = 0; a < nomesAbas.Length; a++)
            {
                sb.AppendLine();
                sb.AppendLine("=== " + nomesAbas[a].ToUpperInvariant() + " ===");
                foreach (GrupoInfo gr in Grupos(a))
                {
                    sb.AppendLine("[" + gr.Titulo + "]");
                    foreach (LinhaInfo l in gr.Linhas)
                        sb.AppendLine("  " + l.Rotulo + ": " + l.Valor);
                }
            }
            return sb.ToString();
        }

        private void CopiarRelatorio()
        {
            if (info == null) { Avisar(I18n.T("Aguarde a leitura terminar.")); return; }
            try
            {
                Clipboard.SetDataObject(MontarRelatorio(), true);
                Avisar(I18n.T("Relatório copiado! Cole onde quiser."));
            }
            catch { Avisar(I18n.T("Não foi possível copiar. Tente novamente.")); }
        }

        private void Avisar(string msg)
        {
            aviso = msg;
            InvalidarRodape();
            tAviso.Stop();
            tAviso.Interval = 3500;
            tAviso.Start();
        }

        private void InvalidarRodape()
        {
            Invalidate(new Rectangle(0, H - Tema.S(56), W, Tema.S(56)));
        }

        // ---------- rolagem ----------
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            int max = Math.Max(0, alturaConteudo - pnl.ClientSize.Height);
            scroll = Math.Max(0, Math.Min(max, scroll - e.Delta / 3));
            pnl.Invalidate();
        }

        // ---------- desenho ----------
        private int AlturaLinha(string valor, int larguraValor)
        {
            int h = TextRenderer.MeasureText(valor, fValor, new Size(larguraValor, 0),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Height;
            return Math.Max(Tema.S(26), h + Tema.S(10));
        }

        private void DesenharConteudo(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int vw = pnl.ClientSize.Width;
            int vh = pnl.ClientSize.Height;

            if (info == null)
            {
                Tema.Texto(g, I18n.T("Lendo informações do sistema..."), fValor, Tema.TextoSecundario, 0, 0, vw, vh, Tema.Centro);
                return;
            }

            List<GrupoInfo> grupos = Grupos(aba);
            if (grupos.Count == 0)
            {
                Tema.Texto(g, I18n.T("Nenhuma informação disponível nesta aba."), fValor, Tema.TextoSecundario, 0, 0, vw, vh, Tema.Centro);
                return;
            }

            int w = vw - Tema.S(12);                       // deixa espaço para a barra de rolagem
            int colRotulo = (int)(w * 0.36);
            int larguraValor = w - colRotulo - Tema.S(14);
            int y = -scroll;

            foreach (GrupoInfo gr in grupos)
            {
                Tema.Texto(g, gr.Titulo, fRot, Tema.Destaque, Tema.S(2), y, w, Tema.S(16), Tema.Esq);
                y += Tema.S(20);

                int[] alt = new int[gr.Linhas.Count];
                int total = Tema.S(10);
                for (int i = 0; i < alt.Length; i++)
                {
                    alt[i] = AlturaLinha(gr.Linhas[i].Valor, larguraValor);
                    total += alt[i];
                }

                using (GraphicsPath p = Tema.Arredondado(new RectangleF(0.5f, y + 0.5f, w - 1f, total - 1f), Tema.S(10)))
                using (SolidBrush b = new SolidBrush(Tema.Card))
                using (Pen pen = new Pen(Tema.CardBorda))
                {
                    g.FillPath(b, p);
                    g.DrawPath(pen, p);
                }

                int yl = y + Tema.S(5);
                using (Pen sep = new Pen(Color.FromArgb(30, 255, 255, 255)))
                {
                    for (int i = 0; i < alt.Length; i++)
                    {
                        LinhaInfo l = gr.Linhas[i];
                        Tema.Texto(g, l.Rotulo, fRotulo, Tema.TextoSecundario, Tema.S(12), yl + Tema.S(4), colRotulo - Tema.S(12), Tema.S(18),
                            TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
                        Tema.Texto(g, l.Valor, fValor, Tema.TextoPrincipal, colRotulo, yl + Tema.S(4), larguraValor, alt[i] - Tema.S(6),
                            TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak);
                        yl += alt[i];
                        if (i < alt.Length - 1)
                            g.DrawLine(sep, Tema.S(12), yl, w - Tema.S(12), yl);
                    }
                }

                y += total + Tema.S(14);
            }

            alturaConteudo = y + scroll;

            // barra de rolagem
            if (alturaConteudo > vh)
            {
                int max = alturaConteudo - vh;
                if (scroll > max) scroll = max;
                int th = Math.Max(Tema.S(24), (int)((long)vh * vh / alturaConteudo));
                int ty = (int)((long)scroll * (vh - th) / max);
                using (GraphicsPath tp = Tema.Arredondado(new RectangleF(vw - Tema.S(6), ty, Tema.S(4), th), Tema.S(2)))
                using (SolidBrush tb = new SolidBrush(Color.FromArgb(70, 78, 96)))
                    g.FillPath(tb, tp);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Tema.DesenharLogo(g, new RectangleF(Tema.S(16), Tema.S(10), Tema.S(26), Tema.S(26)));
            Tema.Texto(g, I18n.T("Informações do sistema"), fTitulo, Tema.TextoPrincipal, Tema.S(52), Tema.S(9), W - Tema.S(110), Tema.S(28), Tema.Esq);

            int xr = Tema.S(16) + Tema.S(180) + Tema.S(14);
            if (aviso.Length > 0)
                Tema.Texto(g, aviso, fPeq, Tema.Verde, xr, H - Tema.S(48), W - xr - Tema.S(16), Tema.S(36), Tema.Esq);
            else
                Tema.Texto(g, I18n.T("Dados lidos do Windows. Timings e voltagem da RAM exigem driver."), fPeq, Tema.TextoSecundario,
                    xr, H - Tema.S(48), W - xr - Tema.S(8), Tema.S(36), TextFormatFlags.Left | TextFormatFlags.WordBreak);

            if (TopLevel)
                    using (Pen borda = new Pen(Tema.CardBorda))
                    g.DrawRectangle(borda, 0, 0, Width - 1, Height - 1);
        }

        // ---------- janela ----------
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (TopLevel) cantosDwm = Nativo.EstiloModerno(Handle, Tema.CardBorda);
            AtualizarRegiao();
        }

        private void AtualizarRegiao()
        {
            if (cantosDwm || !IsHandleCreated || !TopLevel) return;
            using (GraphicsPath p = Tema.Arredondado(new RectangleF(0, 0, Width, Height), Tema.S(12)))
            {
                Region antigo = this.Region;
                this.Region = new Region(p);
                if (antigo != null) antigo.Dispose();
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            AtualizarRegiao();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                tAviso.Stop(); tAviso.Dispose();
                fTitulo.Dispose(); fRot.Dispose(); fRotulo.Dispose(); fValor.Dispose(); fPeq.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // Controle deslizante com brilho neon (clique, arraste ou use as setas)
    public class BarraNeon : Control
    {
        public int Maximo = 100;
        public event Action Mudou;
        private int valor;

        public int Valor
        {
            get { return valor; }
            set
            {
                int v = Math.Max(0, Math.Min(Maximo, value));
                if (v == valor) return;
                valor = v;
                Invalidate();
                if (Mudou != null) Mudou();
            }
        }

        public BarraNeon()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            Cursor = Cursors.Hand;
        }

        private void DoMouse(int x)
        {
            int m = Tema.S(12);
            Valor = (int)Math.Round((x - m) * (double)Maximo / Math.Max(1, Width - m * 2));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (e.Button == MouseButtons.Left) DoMouse(e.X);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (e.Button == MouseButtons.Left) DoMouse(e.X);
        }

        protected override bool IsInputKey(Keys k)
        {
            return k == Keys.Left || k == Keys.Right || base.IsInputKey(k);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Left) Valor = valor - 1;
            else if (e.KeyCode == Keys.Right) Valor = valor + 1;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Tema.Fundo);
            int m = Tema.S(12);
            float cy = Height / 2f;
            float x = m + (Width - m * 2) * (Maximo > 0 ? (float)valor / Maximo : 0f);

            using (Pen trilho = new Pen(Tema.Trilho, Tema.S(4)))
            {
                trilho.StartCap = LineCap.Round;
                trilho.EndCap = LineCap.Round;
                g.DrawLine(trilho, m, cy, Width - m, cy);
            }
            for (int k = 3; k >= 0; k--)
                using (Pen luz = new Pen(Color.FromArgb(k == 0 ? 255 : 70 - k * 18, Tema.Destaque), Tema.S(4) + Tema.S(3) * k))
                {
                    luz.StartCap = LineCap.Round;
                    luz.EndCap = LineCap.Round;
                    g.DrawLine(luz, m, cy, x, cy);
                }
            for (int k = 3; k >= 0; k--)
            {
                float d = Tema.S(12) + Tema.S(4) * k;
                using (SolidBrush b = new SolidBrush(Color.FromArgb(k == 0 ? 255 : 75 - k * 19, Tema.Destaque)))
                    g.FillEllipse(b, x - d / 2f, cy - d / 2f, d, d);
            }
        }
    }

    // ------------------------------------------------------------------
    //  CONFIGURAÇÕES: o que aparece na faixa, posição e início com o Windows
    // ------------------------------------------------------------------
    public class TelaConfig : Form
    {
        private readonly Font fTitulo, fRot, fTexto;
        private bool cantosDwm;
        private readonly int largura;

        public TelaConfig(Configuracao cfg, Action aplicar, bool iniciaComWindows, Func<bool, bool> definirInicio, int largura)
        {
            this.largura = largura;
            this.AutoScaleMode = AutoScaleMode.None;
            this.Text = I18n.T("Configurações");
            this.Icon = Tema.CriarIconeApp();
            this.FormBorderStyle = FormBorderStyle.None;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.ShowInTaskbar = false;
            this.TopMost = true;
            this.BackColor = Tema.Fundo;
            this.KeyPreview = true;

            fTitulo = new Font("Segoe UI", 11f, FontStyle.Bold);
            fRot = new Font("Segoe UI", 7.5f, FontStyle.Bold);
            fTexto = new Font("Segoe UI", 9.5f);

            int y = Tema.S(12);
            Rotulo(I18n.T("Configurações"), fTitulo, Tema.TextoPrincipal, y);
            BotaoIcone fechar = new BotaoIcone("\uE72B", "\u2190");
            fechar.CorFundo = Tema.Fundo;
            fechar.CorHover = Tema.CardBorda;
            fechar.CorIconeHover = Color.White;
            fechar.SetBounds(largura - Tema.S(44), 0, Tema.S(44), Tema.S(40));
            fechar.Click += delegate { Close(); };
            this.Controls.Add(fechar);
            y += Tema.S(40);

            Rotulo(I18n.T("MOSTRAR NA BARRA DE TAREFAS"), fRot, Tema.Destaque, y);
            y += Tema.S(22);
            Caixa(I18n.T("CPU (processador)"), cfg.MostrarCpu, y, delegate(bool v) { cfg.MostrarCpu = v; aplicar(); });
            y += Tema.S(26);
            Caixa(I18n.T("RAM (memória)"), cfg.MostrarRam, y, delegate(bool v) { cfg.MostrarRam = v; aplicar(); });
            y += Tema.S(26);
            Caixa(I18n.T("GPU (placa de vídeo)"), cfg.MostrarGpu, y, delegate(bool v) { cfg.MostrarGpu = v; aplicar(); });
            y += Tema.S(26);
            Caixa(I18n.T("ZONA TÉRMICA (ACPI)"), cfg.MostrarPlaca, y, delegate(bool v) { cfg.MostrarPlaca = v; aplicar(); });
            y += Tema.S(36);

            Label rTransp = Rotulo(I18n.T("TRANSPARÊNCIA DA FAIXA: ") + cfg.Transparencia + "%", fRot, Tema.Destaque, y);
            y += Tema.S(20);
            BarraNeon barraTransp = new BarraNeon();
            barraTransp.Maximo = 70;
            barraTransp.Valor = cfg.Transparencia;
            barraTransp.SetBounds(Tema.S(12), y, largura - Tema.S(24), Tema.S(30));
            barraTransp.Mudou += delegate
            {
                cfg.Transparencia = barraTransp.Valor;
                rTransp.Text = I18n.T("TRANSPARÊNCIA DA FAIXA: ") + cfg.Transparencia + "%";
                aplicar();
            };
            this.Controls.Add(barraTransp);
            y += Tema.S(42);

            Rotulo(I18n.T("INICIALIZAÇÃO"), fRot, Tema.Destaque, y);
            y += Tema.S(22);
            CheckBox cInicio = new CheckBox();
            Estilo(cInicio, I18n.T("Iniciar com o Windows (administrador)"), y);
            cInicio.Checked = iniciaComWindows;
            bool ajustando = false;
            cInicio.CheckedChanged += delegate
            {
                if (ajustando) return;
                bool real = definirInicio(cInicio.Checked);
                if (real == cInicio.Checked) return;
                ajustando = true;       // recusou a permissão: a caixa volta ao estado real
                cInicio.Checked = real;
                ajustando = false;
            };
            y += Tema.S(26);
            Label aviso = Rotulo(I18n.T("Inicie o app como administrador para ler os sensores e o FPS."), fTexto, Tema.Amarelo, y);
            aviso.SetBounds(Tema.S(20), y, largura - Tema.S(36), Tema.S(40));
            y += Tema.S(14);
            y += Tema.S(36);

            Rotulo(I18n.T("POSIÇÃO DA FAIXA AO INICIAR"), fRot, Tema.Destaque, y);
            y += Tema.S(22);
            string[] nomes = new string[] { I18n.T("Ao lado do relógio"), I18n.T("No meio da barra de tarefas"),
                I18n.T("Acima da barra, à esquerda"), I18n.T("Topo da tela, à esquerda"), I18n.T("Topo da tela, à direita") };
            for (int i = 0; i < nomes.Length; i++)
            {
                int idx = i;
                RadioButton r = new RadioButton();
                Estilo(r, nomes[i], y);
                r.Checked = !cfg.FaixaPersonalizada && cfg.PosicaoFaixa == i;
                r.CheckedChanged += delegate
                {
                    if (!r.Checked) return;
                    cfg.PosicaoFaixa = idx;
                    cfg.FaixaPersonalizada = false;
                    aplicar();
                };
                y += Tema.S(26);
            }

            y += Tema.S(6);
            Rotulo(I18n.T("Você também pode arrastar a faixa com o mouse."), fTexto, Tema.TextoSecundario, y);
            y += Tema.S(34);
            this.ClientSize = new Size(largura, y);

            this.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) Close();
            };
            this.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left || !this.TopLevel) return;
                Nativo.ReleaseCapture();
                Nativo.SendMessage(this.Handle, Nativo.WM_NCLBUTTONDOWN, new IntPtr(Nativo.HTCAPTION), IntPtr.Zero);
            };
        }

        private Label Rotulo(string texto, Font fonte, Color cor, int y)
        {
            Label l = new Label();
            l.Text = texto;
            l.Font = fonte;
            l.ForeColor = cor;
            l.SetBounds(Tema.S(16), y, largura - Tema.S(70), Tema.S(22));
            this.Controls.Add(l);
            return l;
        }

        private void Estilo(ButtonBase b, string texto, int y)
        {
            b.Text = texto;
            b.Font = fTexto;
            b.ForeColor = Tema.TextoPrincipal;
            b.Cursor = Cursors.Hand;
            b.SetBounds(Tema.S(20), y, largura - Tema.S(36), Tema.S(24));
            this.Controls.Add(b);
        }

        private void Caixa(string texto, bool marcado, int y, Action<bool> mudou)
        {
            CheckBox c = new CheckBox();
            Estilo(c, texto, y);
            c.Checked = marcado;
            c.CheckedChanged += delegate { mudou(c.Checked); };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (TopLevel) cantosDwm = Nativo.EstiloModerno(Handle, Tema.CardBorda);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (cantosDwm || !TopLevel) return;
            using (Pen borda = new Pen(Tema.CardBorda))
                e.Graphics.DrawRectangle(borda, 0, 0, Width - 1, Height - 1);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) { fTitulo.Dispose(); fRot.Dispose(); fTexto.Dispose(); }
        }
    }

    // ------------------------------------------------------------------
    //  FAIXA NA BARRA DE TAREFAS
    //  Mini-painel que fica sobre o espaço livre da barra, ao lado da bandeja.
    //   - não rouba o foco, não aparece no Alt+Tab, não cria botão na barra
    //   - some sozinho quando um app está em tela cheia (jogo / vídeo)
    //   - clique: abre o painel | arrastar: reposiciona | botão direito: opções
    // ------------------------------------------------------------------
    public class FaixaBarra : Form
    {
        private class Item
        {
            public string Rotulo;
            public string Valor;
            public Color Cor;
        }

        private readonly List<Item> itens = new List<Item>();
        private int[] larguras = new int[0];
        private readonly Configuracao cfg;
        private readonly Font fRotulo;
        private readonly Font fValor;
        private readonly ToolTip dica = new ToolTip();
        private string dicaTexto = "";
        private readonly System.Windows.Forms.Timer vigia = new System.Windows.Forms.Timer();
        private bool cantosDwm;
        private bool arrastando, moveu, ignorarMouse;
        private Point arrastoMouse, arrastoForm;

        private DadosHardware ultimosDados;
        private bool modoOverlay;
        private double fpsAtual;
        private int foraTelaCheia;
        private readonly System.Windows.Forms.Timer cliqueTimer = new System.Windows.Forms.Timer();

        // efeito visual de "limpando memória" no bloco da RAM
        private readonly System.Windows.Forms.Timer animTimer = new System.Windows.Forms.Timer();
        private bool limpando;
        private string textoResultado;
        private double animFase;
        private DateTime inicioEfeito = DateTime.MinValue;
        private DateTime fimEfeito = DateTime.MinValue;

        public Action AoClicar;
        public Action AoDuploClique;
        public LeitorFps Fps;

        // aniversário do criador: um bolo pequeno no começo da faixa
        private const string ROTULO_AVISO = "BOLO";   // só identifica o item, não é desenhado
        public Action AoClicarAviso;
        private bool avisoAtivo;

        // com o painel aberto, a dica da faixa fica desligada para não cobrir o painel
        private bool painelAberto;
        private bool mouseNaRam;
        private string dicaMostrada = "";

        public void DefinirDica(bool ligada) { painelAberto = !ligada; AtualizarDica(); }

        // em cima da RAM: só o convite ao duplo clique; no resto: a dica completa (se o painel estiver fechado)
        private void AtualizarDica()
        {
            string t = mouseNaRam ? I18n.T("Dê duplo clique que libero memória RAM") : (painelAberto ? "" : dicaTexto);
            string chave = (mouseNaRam ? "ram:" : "geral:") + t;
            if (chave == dicaMostrada) return;
            dicaMostrada = chave;
            if (mouseNaRam)
            {
                // mostrada à força, acima da faixa, mesmo com o app em segundo plano
                dica.SetToolTip(this, "");
                dica.Show(t, this, 0, -Tema.S(28));
            }
            else
            {
                dica.Hide(this);
                dica.SetToolTip(this, t);
            }
        }

        // resultado da limpeza, numa caixa acima da faixa
        public void Avisar(string msg)
        {
            dica.SetToolTip(this, "");
            dica.Show(msg, this, 0, -Tema.S(28), 5000);
            dicaMostrada = "aviso";
        }

        private bool SobreRam(int px)
        {
            int x = Tema.S(8);
            for (int i = 0; i < itens.Count && i < larguras.Length; i++)
            {
                if (px >= x && px < x + larguras[i]) return itens[i].Rotulo == "RAM";
                x += larguras[i];
            }
            return false;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            mouseNaRam = false;
            AtualizarDica();
        }

        public void DefinirAviso(bool ativo)
        {
            if (ativo == avisoAtivo) return;
            avisoAtivo = ativo;
            Reconstruir();
            Verificar();
        }

        public FaixaBarra(Configuracao cfg)
        {
            this.cfg = cfg;
            this.AutoScaleMode = AutoScaleMode.None;
            this.FormBorderStyle = FormBorderStyle.None;
            this.ShowInTaskbar = false;
            this.TopMost = true;
            this.StartPosition = FormStartPosition.Manual;
            this.BackColor = Tema.FaixaFundo;
            this.DoubleBuffered = true;
            this.SetStyle(ControlStyles.ResizeRedraw, true);
            this.Opacity = Opacidade(cfg);
            this.Cursor = Cursors.Hand;
            this.Size = new Size(Tema.S(120), Tema.S(34));
            this.ignorarMouse = cfg.FaixaIgnoraMouse;

            fRotulo = new Font("Segoe UI", 7f, FontStyle.Bold);
            fValor = new Font("Segoe UI", 10f, FontStyle.Bold);

            dica.ShowAlways = true;   // a faixa nunca fica ativa

            vigia.Interval = 1000;
            vigia.Tick += delegate { Verificar(); };

            animTimer.Interval = 40;
            animTimer.Tick += delegate { PassoAnimacao(); };

            // clique simples espera um instante para saber se virá o segundo clique
            cliqueTimer.Tick += delegate
            {
                cliqueTimer.Stop();
                if (AoClicar != null) AoClicar();
            };
        }

        public bool IgnorarMouse
        {
            get { return ignorarMouse; }
            set { ignorarMouse = value; if (IsHandleCreated) AplicarEstiloMouse(); }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= Nativo.WS_EX_NOACTIVATE | Nativo.WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            cantosDwm = Nativo.EstiloModerno(Handle, Tema.CardBorda);
            AplicarEstiloMouse();
            AtualizarRegiao();
        }

        private void AplicarEstiloMouse()
        {
            int ex = Nativo.GetWindowLong(Handle, Nativo.GWL_EXSTYLE);
            if (ignorarMouse || modoOverlay) ex |= Nativo.WS_EX_TRANSPARENT; else ex &= ~Nativo.WS_EX_TRANSPARENT;
            Nativo.SetWindowLong(Handle, Nativo.GWL_EXSTYLE, ex);
        }

        private void AtualizarRegiao()
        {
            if (cantosDwm || !IsHandleCreated) return;
            using (GraphicsPath p = Tema.Arredondado(new RectangleF(0, 0, Width, Height), Tema.S(8)))
            {
                Region antigo = this.Region;
                this.Region = new Region(p);
                if (antigo != null) antigo.Dispose();
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            AtualizarRegiao();
        }

        public void Iniciar()
        {
            if (!IsHandleCreated) CreateHandle();
            vigia.Start();
        }

        // ---------- dados ----------
        private static Item NovoItem(string rotulo, string valor, Color cor)
        {
            Item i = new Item();
            i.Rotulo = rotulo; i.Valor = valor; i.Cor = cor;
            return i;
        }

        public void Atualizar(DadosHardware d)
        {
            ultimosDados = d;
            Reconstruir();
            Verificar();
        }

        private void Reconstruir()
        {
            DadosHardware d = ultimosDados;
            if (d == null) return;

            List<Item> novos = new List<Item>();
            // em tela cheia o bolo não entra no overlay, para não atrapalhar o jogo
            if (avisoAtivo && !modoOverlay) novos.Add(NovoItem(ROTULO_AVISO, "", Color.White));
            if (modoOverlay && cfg.MostrarFps && Fps != null)
            {
                if (fpsAtual > 0)
                    novos.Add(NovoItem("FPS", ((int)Math.Round(fpsAtual)).ToString(),
                        fpsAtual < 30 ? Tema.Vermelho : (fpsAtual < 55 ? Tema.Amarelo : Tema.Verde)));
                else
                    novos.Add(NovoItem("FPS", "N/D", Tema.TextoSecundario));
            }
            if (cfg.MostrarCpu) novos.Add(NovoItem(I18n.T("CPU"), d.CpuUso + "%", Tema.Nivel(d.CpuUso, 65, 85)));
            if (cfg.MostrarRam) novos.Add(NovoItem("RAM", ((int)Math.Round(d.RamPct)) + "%", Tema.Nivel(d.RamPct, 70, 85)));
            if (cfg.MostrarGpu && d.GpuTemp > 0)
                novos.Add(NovoItem("GPU", ((int)Math.Round(d.GpuTemp)) + "°C", Tema.Nivel(d.GpuTemp, 65, 82)));
            if (cfg.MostrarPlaca && d.PlacaTempPrincipal > 0)
                novos.Add(NovoItem(I18n.T("ZONA"),((int)Math.Round(d.PlacaTempPrincipal)) + "°C", Tema.Nivel(d.PlacaTempPrincipal, 55, 75)));

            itens.Clear();
            itens.AddRange(novos);

            larguras = new int[itens.Count];
            for (int i = 0; i < itens.Count; i++)
            {
                int w1 = Tema.Medir(itens[i].Rotulo, fRotulo).Width;
                int w2 = Tema.Medir(itens[i].Valor, fValor).Width;
                larguras[i] = Math.Max(Math.Max(w1, w2) + Tema.S(16), Tema.S(44));
                if (itens[i].Rotulo == ROTULO_AVISO) larguras[i] = Tema.S(28);
            }

            // dica ao passar o mouse
            List<string> linhas = new List<string>();
            linhas.Add(I18n.T("CPU: ") + d.CpuNome + "  (" + d.CpuUso + "%)");
            linhas.Add(string.Format(I18n.T("RAM: {0:F1} / {1:F1} GB  ({2:F0}%)"), d.RamUsadaGB, d.RamTotalGB, d.RamPct));
            if (d.GpuTemp > 0)
                linhas.Add(string.Format(I18n.T("GPU: {0:F0} °C  |  Uso {1}%  |  Cooler {2}%"), d.GpuTemp, d.GpuUsoPct, d.GpuCoolerPct));
            foreach (KeyValuePair<string, double> z in d.PlacaZonas)
                linhas.Add(string.Format("{0}: {1:F1} °C", z.Key, z.Value));
            foreach (KeyValuePair<string, int> k in d.Discos)
                linhas.Add(string.Format("{0}: {1} °C", k.Key, k.Value));
            if (avisoAtivo) linhas.Add(I18n.T("Hoje é aniversário do criador do app (clique no bolo)"));
            linhas.Add(I18n.T("Clique: abrir painel   |   Duplo clique: limpar memória RAM"));
            string texto = string.Join("\n", linhas.ToArray());
            dicaTexto = texto;
            AtualizarDica();

            Invalidate();
        }

        // fica sempre abaixo de 100% para o "ignorar o mouse" continuar funcionando
        private static double Opacidade(Configuracao c) { return Math.Min(0.99, (100 - c.Transparencia) / 100.0); }

        // chamado pela tela de Configurações
        public void Aplicar()
        {
            this.Opacity = Opacidade(cfg);
            if (IsHandleCreated) AplicarEstiloMouse();
            Reconstruir();
            Verificar();
        }

        // ---------- posição e visibilidade ----------
        private static bool ObterBarra(out Rectangle barra, out int trayEsq)
        {
            barra = Rectangle.Empty;
            trayEsq = 0;
            IntPtr h = Nativo.FindWindow("Shell_TrayWnd", null);
            Nativo.RECT r;
            if (h == IntPtr.Zero || !Nativo.GetWindowRect(h, out r)) return false;
            barra = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);

            IntPtr t = Nativo.FindWindowEx(h, IntPtr.Zero, "TrayNotifyWnd", null);
            Nativo.RECT rt;
            if (t != IntPtr.Zero && Nativo.GetWindowRect(t, out rt)) trayEsq = rt.Left;
            else trayEsq = barra.Right - Tema.S(250);
            return true;
        }

        private static bool PosicaoVisivel(Point p, Size s)
        {
            Rectangle r = new Rectangle(p, s);
            foreach (Screen sc in Screen.AllScreens)
                if (sc.Bounds.IntersectsWith(r)) return true;
            return false;
        }

        public void Posicionar()
        {
            if (arrastando || larguras.Length == 0) return;

            int w = Tema.S(8) * 2;
            for (int i = 0; i < larguras.Length; i++) w += larguras[i];

            if (modoOverlay)
            {
                // jogo / vídeo em tela cheia: a faixa vira um overlay no canto da tela
                Rectangle sc = Screen.FromHandle(Nativo.GetForegroundWindow()).Bounds;
                int mg = Tema.S(10);
                int hh = Tema.S(34);
                int xx = (cfg.OverlayCanto % 2 == 0) ? sc.Left + mg : sc.Right - w - mg;
                int yy = (cfg.OverlayCanto < 2) ? sc.Top + mg : sc.Bottom - hh - mg;
                Rectangle alvoOv = new Rectangle(xx, yy, w, hh);
                if (this.Bounds != alvoOv) { this.SetBounds(alvoOv.X, alvoOv.Y, alvoOv.Width, alvoOv.Height); Invalidate(); }
                return;
            }

            Rectangle barra; int trayEsq;
            bool temBarra = ObterBarra(out barra, out trayEsq);
            bool horizontal = temBarra && barra.Width >= barra.Height && barra.Height >= Tema.S(24);

            int h = Tema.S(34);
            if (horizontal) h = Math.Max(Tema.S(28), Math.Min(Tema.S(34), barra.Height - Tema.S(4)));

            Point p;
            Size tam = new Size(w, h);
            if (cfg.FaixaPersonalizada && PosicaoVisivel(new Point(cfg.FaixaX, cfg.FaixaY), tam))
            {
                p = new Point(cfg.FaixaX, cfg.FaixaY);
                // se a faixa cresceu (ex.: apareceu a PLACA), não deixa cobrir a bandeja e o relógio
                Rectangle naBarra = new Rectangle(p, tam);
                if (horizontal && naBarra.IntersectsWith(barra) && p.X < trayEsq && p.X + w > trayEsq - Tema.S(8))
                    p.X = Math.Max(barra.Left + Tema.S(4), trayEsq - w - Tema.S(8));
            }
            else if (cfg.PosicaoFaixa >= 2)
            {
                Rectangle area = Screen.PrimaryScreen.WorkingArea;
                int px = cfg.PosicaoFaixa == 4 ? area.Right - w - Tema.S(8) : area.Left + Tema.S(8);
                int py = cfg.PosicaoFaixa == 2 ? area.Bottom - h - Tema.S(8) : area.Top + Tema.S(8);
                p = new Point(px, py);
            }
            else if (horizontal)
            {
                int x = cfg.PosicaoFaixa == 1
                    ? barra.Left + (barra.Width - w) / 2
                    : Math.Min(trayEsq - w - Tema.S(8), barra.Right - w - Tema.S(8));
                x = Math.Max(barra.Left + Tema.S(4), x);
                p = new Point(x, barra.Top + (barra.Height - h) / 2);
            }
            else
            {
                // barra lateral ou oculta automaticamente: flutua no canto inferior direito
                Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                p = new Point(wa.Right - w - Tema.S(8), wa.Bottom - h - Tema.S(8));
            }

            Rectangle alvo = new Rectangle(p, tam);
            if (this.Bounds != alvo) { this.SetBounds(alvo.X, alvo.Y, alvo.Width, alvo.Height); Invalidate(); }
        }

        public void Verificar()
        {
            bool telaCheia = false;
            try
            {
                int st;
                if (Nativo.SHQueryUserNotificationState(out st) == 0)
                    telaCheia = (st == 2 || st == 3 || st == 4);
            }
            catch { }

            bool overlay = telaCheia && cfg.OverlayTelaCheia;

            // FPS só é lido enquanto há um app em tela cheia (o PresentMon é encerrado depois)
            double fps = 0;
            if (Fps != null)
            {
                if (overlay && cfg.MostrarFps)
                {
                    foraTelaCheia = 0;
                    Fps.Ativar();
                    fps = Fps.ObterFps(Nativo.PidPrimeiroPlano());
                }
                else
                {
                    foraTelaCheia++;
                    if (foraTelaCheia == 15) Fps.Desativar();
                }
            }

            bool mudou = overlay != modoOverlay || Math.Abs(fps - fpsAtual) >= 0.5;
            if (overlay != modoOverlay)
            {
                modoOverlay = overlay;
                if (IsHandleCreated) AplicarEstiloMouse();   // overlay nunca captura o mouse
            }
            fpsAtual = fps;
            if (mudou) Reconstruir();

            bool mostrar = (telaCheia ? cfg.OverlayTelaCheia : cfg.FaixaVisivel) && itens.Count > 0;
            if (mostrar)
            {
                Posicionar();
                if (!Visible) Show();
                // mantém por cima da barra de tarefas (que sobe ao ser clicada), sem roubar foco
                Nativo.SetWindowPos(Handle, Nativo.HWND_TOPMOST, 0, 0, 0, 0,
                    Nativo.SWP_NOMOVE | Nativo.SWP_NOSIZE | Nativo.SWP_NOACTIVATE);
            }
            else if (Visible)
            {
                Hide();
            }
        }

        // ---------- efeito de limpeza da RAM ----------
        public void IniciarEfeitoLimpeza()
        {
            limpando = true;
            textoResultado = null;
            inicioEfeito = DateTime.Now;
            animFase = 0;
            animTimer.Start();
            Invalidate();
        }

        public void FinalizarEfeitoLimpeza(double liberadoMB)
        {
            limpando = false;
            textoResultado = liberadoMB >= 50 ? "-" + ((int)Math.Round(liberadoMB)) + " MB" : "OK";
            fimEfeito = DateTime.Now.AddMilliseconds(3200);
            animTimer.Start();
            Invalidate();
        }

        private void PassoAnimacao()
        {
            animFase += 0.035;
            if (animFase >= 1.0) animFase -= 1.0;
            DateTime agora = DateTime.Now;
            if (limpando && (agora - inicioEfeito).TotalSeconds > 20) limpando = false;   // segurança
            if (!limpando && (textoResultado == null || agora > fimEfeito))
            {
                textoResultado = null;
                animTimer.Stop();
            }
            Invalidate();
        }

        private void DesenharEfeitoRam(Graphics g, int x, int w)
        {
            Rectangle bloco = new Rectangle(x + Tema.S(2), Tema.S(3), w - Tema.S(4), Height - Tema.S(6));
            using (GraphicsPath p = Tema.Arredondado(bloco, Tema.S(6)))
            {
                Color baseCor;
                int alfa;
                if (limpando)
                {
                    baseCor = Tema.Destaque;
                    alfa = 34;
                }
                else
                {
                    baseCor = Tema.Verde;
                    double resta = Math.Max(0.0, Math.Min(1.0, (fimEfeito - DateTime.Now).TotalMilliseconds / 3200.0));
                    alfa = (int)(60 * resta);
                }
                using (SolidBrush b = new SolidBrush(Color.FromArgb(alfa, baseCor)))
                    g.FillPath(b, p);

                if (limpando)
                {
                    // faixa de luz varrendo o bloco da esquerda para a direita
                    int bw = Math.Max(Tema.S(14), bloco.Width * 6 / 10);
                    int bx = bloco.X - bw + (int)((bloco.Width + bw) * animFase);
                    g.SetClip(p, CombineMode.Replace);
                    using (LinearGradientBrush lg = new LinearGradientBrush(new Rectangle(bx, bloco.Y, bw, bloco.Height),
                        Color.Transparent, Color.Transparent, LinearGradientMode.Horizontal))
                    {
                        ColorBlend cb = new ColorBlend();
                        cb.Colors = new Color[] { Color.FromArgb(0, Tema.Destaque), Color.FromArgb(120, Tema.Destaque), Color.FromArgb(0, Tema.Destaque) };
                        cb.Positions = new float[] { 0f, 0.5f, 1f };
                        lg.InterpolationColors = cb;
                        g.FillRectangle(lg, bx, bloco.Y, bw, bloco.Height);
                    }
                    g.ResetClip();
                }
            }
        }

        // bolo pequeno e limpo: sem moldura, texto ou animação
        private void DesenharBolo(Graphics g, int x, int w)
        {
            float u = Tema.S(100) / 120f;
            float cx = x + w / 2f;
            float cy = Height / 2f;

            using (SolidBrush massa = new SolidBrush(Color.FromArgb(244, 114, 182)))
            using (SolidBrush creme = new SolidBrush(Color.White))
            using (SolidBrush vela = new SolidBrush(Tema.Destaque))
            using (SolidBrush fogo = new SolidBrush(Tema.Amarelo))
            {
                g.FillRectangle(massa, cx - 9 * u, cy + 1 * u, 18 * u, 9 * u);       // bolo
                g.FillRectangle(creme, cx - 9 * u, cy - 1 * u, 18 * u, 3 * u);       // cobertura
                for (int i = 0; i < 4; i++)                                          // gotas da cobertura
                    g.FillEllipse(creme, cx - 9 * u + i * 4.6f * u, cy, 4.2f * u, 4 * u);
                g.FillRectangle(vela, cx - 1.2f * u, cy - 6 * u, 2.4f * u, 5 * u);   // vela
                g.FillEllipse(fogo, cx - 1.8f * u, cy - 11 * u, 3.6f * u, 5 * u);    // chama
            }
        }

        // ---------- desenho ----------
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (GraphicsPath borda = Tema.Arredondado(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Tema.S(8)))
            using (Pen pb = new Pen(Tema.CardBorda))
                g.DrawPath(pb, borda);

            int hl = fRotulo.Height;
            int hv = fValor.Height;
            int total = hl + hv - Tema.S(2);
            int y0 = Math.Max(0, (Height - total) / 2);

            int x = Tema.S(8);
            using (Pen sep = new Pen(Tema.CardBorda))
            {
                for (int i = 0; i < itens.Count && i < larguras.Length; i++)
                {
                    Item it = itens[i];
                    int w = larguras[i];
                    string valorTxt = it.Valor;
                    Color valorCor = it.Cor;
                    int infl = 0;
                    if (it.Rotulo == ROTULO_AVISO)
                    {
                        DesenharBolo(g, x, w);
                        x += w;
                        continue;
                    }
                    if (it.Rotulo == "RAM" && (limpando || textoResultado != null))
                    {
                        DesenharEfeitoRam(g, x, w);
                        if (limpando)
                        {
                            valorTxt = new string('\u00B7', 1 + (int)(animFase * 3.0));   // · ·· ··· animado
                            valorCor = Tema.Destaque;
                        }
                        else
                        {
                            valorTxt = textoResultado;
                            valorCor = Tema.Verde;
                            infl = Tema.S(14);
                        }
                    }
                    Tema.Texto(g, it.Rotulo, fRotulo, Tema.TextoSecundario, x, y0, w, hl, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    Tema.Texto(g, valorTxt, fValor, valorCor, x - infl, y0 + hl - Tema.S(2), w + infl * 2, hv, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    x += w;
                    if (i < itens.Count - 1)
                        g.DrawLine(sep, x, Tema.S(8), x, Height - Tema.S(8));
                }
            }
        }

        // ---------- mouse: clique abre o painel, arrastar reposiciona ----------
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                arrastando = true;
                moveu = false;
                arrastoMouse = Control.MousePosition;
                arrastoForm = this.Location;
                this.Capture = true;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!arrastando)
            {
                mouseNaRam = SobreRam(e.X);
                AtualizarDica();
                return;
            }
            Point m = Control.MousePosition;
            int dx = m.X - arrastoMouse.X;
            int dy = m.Y - arrastoMouse.Y;
            if (!moveu && Math.Abs(dx) + Math.Abs(dy) < Tema.S(5)) return;
            moveu = true;
            this.Location = new Point(arrastoForm.X + dx, arrastoForm.Y + dy);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!arrastando) return;
            arrastando = false;
            this.Capture = false;
            if (moveu)
            {
                cfg.FaixaPersonalizada = true;
                cfg.FaixaX = this.Left;
                cfg.FaixaY = this.Top;
                cfg.Salvar();
            }
            else if (e.Button == MouseButtons.Left && itens.Count > 0 && larguras.Length > 0 &&
                     itens[0].Rotulo == ROTULO_AVISO && e.X < Tema.S(8) + larguras[0])
            {
                if (AoClicarAviso != null) AoClicarAviso();
            }
            else if (e.Button == MouseButtons.Left)
            {
                if (cliqueTimer.Enabled)
                {
                    cliqueTimer.Stop();
                    if (AoDuploClique != null) AoDuploClique();
                }
                else
                {
                    cliqueTimer.Interval = Math.Max(200, SystemInformation.DoubleClickTime);
                    cliqueTimer.Start();
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                vigia.Stop();
                vigia.Dispose();
                cliqueTimer.Stop();
                cliqueTimer.Dispose();
                animTimer.Stop();
                animTimer.Dispose();
                dica.Dispose();
                fRotulo.Dispose();
                fValor.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // ------------------------------------------------------------------
    //  PAINEL PRINCIPAL
    // ------------------------------------------------------------------
    public class Form1 : Form
    {
        private const string VERSAO = "1.7";   // altere aqui a cada nova versão
        // endereço do GitHub do autor, começando com https://  (vazio = o link não aparece)
        private static readonly string LINK_GITHUB = "https://github.com/dwsdjavan-lab";
        private const int ID_HOTKEY = 0x4D31;
        private const int MAX_PONTOS = 60;

        private readonly Configuracao cfg;
        private LeitorHardware leitor;
        private FaixaBarra faixa;
        private NotifyIcon trayIcon;
        private ContextMenuStrip menu;
        private ToolStripMenuItem miFaixa, miMouse, miHud, miFixar, miOverlay, miFps, miCantos, miLimparInicio, miInicio;
        private LeitorFps fps;
        private TelaDoacao telaDoacao;
        private TelaDoacao telaAviso;   // mensagem de aniversário aberta pelo bolo
        private TelaInfo telaInfo;
        private BotaoIcone btnInfo;
        private BotaoIcone btnApoio;
        private volatile bool limpando;
        private IntPtr hIconTray = IntPtr.Zero;

        private PainelSuave pnlTopo, pnlDashboard;
        private Label lblRodape;
        private BotaoIcone btnFixar, btnHud, btnFechar, btnConfig;
        private TelaConfig telaConfig;
        private PainelSuave pnlVista;
        private readonly System.Windows.Forms.Timer tOlho = new System.Windows.Forms.Timer();
        private Form vista;   // tela aberta dentro do painel (null = medidores)

        private DadosHardware dados = new DadosHardware();
        private readonly List<double> histPlaca = new List<double>();
        private readonly List<double> histGpu = new List<double>();
        private DateTime ultimaAtualizacao = DateTime.MinValue;

        private bool primeiraVez = true;
        private bool saindo;
        private bool fixada;
        private bool modoHud;
        private bool cantosDwm;
        private bool jaPosicionado;
        private int ultimaOcultacao;

        private readonly Font fTituloApp, fTitulo, fNome, fSub, fGrande, fValor, fLinha, fLinhaValor, fMini;

        // alturas dos blocos (já na escala do monitor)
        private readonly int hAnel, hGpu, hGraf;

        [STAThread]
        public static void Main()
        {
            // instância única: abrir de novo (ou iniciar com o Windows + atalho) não cria uma segunda faixa
            bool primeira;
            using (System.Threading.Mutex trava = new System.Threading.Mutex(true, @"Local\SystemMonitor_9F3B2A71", out primeira))
            {
                if (!primeira) return;

                try { Nativo.SetProcessDPIAware(); } catch { }   // texto nítido em telas com escala 125% / 150%
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Tema.Iniciar();
                Application.Run(new Form1());
                GC.KeepAlive(trava);
            }
        }

        public Form1()
        {
            cfg = Configuracao.Carregar();
            I18n.Idioma = cfg.Bandeira;
            fixada = cfg.FixarPainel;

            hAnel = Tema.S(146);
            hGpu = Tema.S(104);
            hGraf = Tema.S(140);

            fTituloApp = new Font("Segoe UI", 10f, FontStyle.Bold);
            fTitulo = new Font("Segoe UI", 7.5f, FontStyle.Bold);
            fNome = new Font("Segoe UI", 9f);
            fSub = new Font("Segoe UI", 8.5f);
            fGrande = new Font("Segoe UI", 16f, FontStyle.Bold);
            fValor = new Font("Segoe UI", 13f, FontStyle.Bold);
            fLinha = new Font("Segoe UI", 9f);
            fLinhaValor = new Font("Segoe UI", 9f, FontStyle.Bold);
            fMini = new Font("Segoe UI", 7.5f);

            this.AutoScaleMode = AutoScaleMode.None;
            this.Text = "System Monitor";
            this.Icon = Tema.CriarIconeApp();
            this.ShowInTaskbar = false;
            this.FormBorderStyle = FormBorderStyle.None;
            this.StartPosition = FormStartPosition.Manual;
            this.BackColor = Tema.Fundo;
            this.DoubleBuffered = true;
            this.TopMost = fixada;
            this.KeyPreview = true;
            this.Padding = new Padding(1);
            this.Size = new Size(Tema.S(430), Tema.S(680));

            this.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.F8) AlternarHud();
                else if (e.KeyCode == Keys.Escape)
                {
                    if (vista != null) FecharVista(); else Ocultar();
                }
            };

            ConfigurarTopo();
            ConfigurarCorpo();
            ConfigurarMenuETray();

            // no modo HUD o mouse atravessa o painel, menos quando está em cima do olho (para desativar)
            tOlho.Interval = 80;
            tOlho.Tick += delegate
            {
                if (!modoHud || !Visible || !IsHandleCreated) return;
                bool noOlho = btnHud.RectangleToScreen(btnHud.ClientRectangle).Contains(Control.MousePosition);
                int ex = Nativo.GetWindowLong(Handle, Nativo.GWL_EXSTYLE);
                int novo = noOlho ? (ex & ~Nativo.WS_EX_TRANSPARENT) : (ex | Nativo.WS_EX_TRANSPARENT);
                if (novo != ex) Nativo.SetWindowLong(Handle, Nativo.GWL_EXSTYLE, novo);
            };
        }

        // O painel nasce escondido: ao abrir o programa só a faixa aparece na barra de tarefas.
        protected override void SetVisibleCore(bool value)
        {
            if (primeiraVez)
            {
                primeiraVez = false;
                if (!IsHandleCreated) CreateHandle();
                value = false;
                IniciarServicos();
            }
            base.SetVisibleCore(value);
        }

        protected override bool ShowWithoutActivation { get { return modoHud; } }

        private void IniciarServicos()
        {
            faixa = new FaixaBarra(cfg);
            this.VisibleChanged += delegate { if (faixa != null && !faixa.IsDisposed) faixa.DefinirDica(!Visible); };
            faixa.DefinirDica(!Visible);
            faixa.AoClicar = AlternarPainel;
            faixa.AoDuploClique = LimparRam;
            faixa.AoClicarAviso = AbrirAvisoAniversario;
            fps = new LeitorFps();
            faixa.Fps = fps;
            faixa.ContextMenuStrip = menu;
            faixa.IgnorarMouse = cfg.FaixaIgnoraMouse;
            faixa.Iniciar();

            leitor = new LeitorHardware();
            leitor.NovaLeitura += AoNovaLeitura;
            leitor.IntervaloMs = 3000;
            leitor.Iniciar();

            // limpeza automática da RAM ao iniciar (espera 10 s para o Windows terminar de carregar os programas)
            if (cfg.LimparAoIniciar)
            {
                System.Windows.Forms.Timer tInicio = new System.Windows.Forms.Timer();
                tInicio.Interval = 10000;
                tInicio.Tick += delegate { tInicio.Stop(); tInicio.Dispose(); LimparRam(); };
                tInicio.Start();
            }

            // aviso de aniversário: confere 2 s após abrir e depois a cada segundo
            System.Windows.Forms.Timer tAniversario = new System.Windows.Forms.Timer();
            tAniversario.Interval = 2000;
            tAniversario.Tick += delegate { tAniversario.Interval = 1000; VerificarAniversario(); };
            tAniversario.Start();

            if (!cfg.DicaMostrada)
            {
                cfg.DicaMostrada = true;
                cfg.Salvar();
                trayIcon.ShowBalloonTip(4000, "System Monitor",
                    I18n.T("Monitor ativo na barra de tarefas. Clique na faixa para abrir o painel, arraste para mover e use o botão direito para opções."),
                    ToolTipIcon.Info);
            }
        }

        // ---------- janela: estilo, hotkey, região ----------
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            cantosDwm = Nativo.EstiloModerno(Handle, Tema.CardBorda);
            AtualizarRegiao();
            Nativo.RegisterHotKey(Handle, ID_HOTKEY, 0x0003, 0x77);   // Ctrl + Alt + F8
            if (modoHud) AplicarBitsHud(true);
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            try { Nativo.UnregisterHotKey(Handle, ID_HOTKEY); } catch { }
            base.OnHandleDestroyed(e);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Nativo.WM_HOTKEY && m.WParam.ToInt32() == ID_HOTKEY)
            {
                AlternarHud();
                return;
            }
            base.WndProc(ref m);
        }

        private void AtualizarRegiao()
        {
            if (cantosDwm || !IsHandleCreated) return;
            using (GraphicsPath p = Tema.Arredondado(new RectangleF(0, 0, Width, Height), Tema.S(10)))
            {
                Region antigo = this.Region;
                this.Region = new Region(p);
                if (antigo != null) antigo.Dispose();
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            AtualizarRegiao();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen p = new Pen(Tema.CardBorda))
                e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (leitor != null)
            {
                leitor.IntervaloMs = Visible ? 1500 : 3000;
                if (Visible) leitor.ForcarAgora();
            }
        }

        // Clicou fora e o painel não está fixado: fecha, como os menus do Windows
        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (Visible && !fixada && !modoHud && !saindo) Ocultar();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing && !saindo)
            {
                e.Cancel = true;
                Ocultar();
                return;
            }
            base.OnFormClosing(e);
        }

        // ---------- montagem da interface ----------
        private void ConfigurarTopo()
        {
            pnlTopo = new PainelSuave();
            pnlTopo.Dock = DockStyle.Top;
            pnlTopo.Height = Tema.S(48);
            pnlTopo.BackColor = Tema.Topo;
            pnlTopo.Paint += DesenharTopo;
            pnlTopo.MouseDown += ArrastarJanela;

            btnConfig = CriarBotao("\uE713", "C");
            btnConfig.Click += delegate { AbrirConfig(); };

            btnFixar = CriarBotao("\uE718", "P");
            btnFixar.Ativo = fixada;
            btnFixar.Click += delegate { AlternarFixar(); };

            btnHud = CriarBotao("\uE890", "H");
            btnHud.Click += delegate { AlternarHud(); };

            btnFechar = CriarBotao("\uE8BB", "\u2715");
            btnFechar.CorHover = Color.FromArgb(196, 43, 28);
            btnFechar.CorIconeHover = Color.White;
            btnFechar.Click += delegate { Ocultar(); };

            btnInfo = CriarBotao("\uE946", "i");
            btnInfo.Click += delegate { AbrirInfo(); };

            btnApoio = CriarBotao("\uE006", "\u2764");
            btnApoio.UsarTexto("Segoe UI Symbol", 11f);
            btnApoio.CorIcone = Color.FromArgb(244, 114, 182);
            btnApoio.CorIconeHover = Color.FromArgb(251, 146, 190);
            btnApoio.Click += delegate { AbrirDoacao(); };

            // o último adicionado fica mais à direita
            pnlTopo.Controls.Add(btnConfig);
            pnlTopo.Controls.Add(btnInfo);
            pnlTopo.Controls.Add(btnApoio);
            pnlTopo.Controls.Add(btnFixar);
            pnlTopo.Controls.Add(btnHud);
            pnlTopo.Controls.Add(btnFechar);
        }

        private BotaoIcone CriarBotao(string glyph, string fallback)
        {
            BotaoIcone b = new BotaoIcone(glyph, fallback);
            b.Dock = DockStyle.Right;
            b.Width = Tema.S(44);
            return b;
        }

        private void ConfigurarCorpo()
        {
            pnlDashboard = new PainelSuave();
            pnlDashboard.Dock = DockStyle.Fill;
            pnlDashboard.BackColor = Tema.Fundo;
            pnlDashboard.Paint += DesenharDashboard;
            pnlDashboard.MouseDown += ArrastarJanela;

            lblRodape = new Label();
            lblRodape.Text = I18n.T("Ctrl+Alt+F8: modo HUD   \u2022   Esc: fechar");
            lblRodape.ForeColor = Tema.TextoSecundario;
            lblRodape.BackColor = Tema.Topo;
            lblRodape.Font = new Font("Segoe UI", 7.5f);
            lblRodape.AutoSize = false;
            lblRodape.TextAlign = ContentAlignment.MiddleCenter;
            lblRodape.Dock = DockStyle.Bottom;
            lblRodape.Height = Tema.S(24);
            lblRodape.MouseDown += CliqueRodape;
            lblRodape.MouseMove += delegate(object s, MouseEventArgs e)
            {
                bool clicavel = AreaBandeira().Contains(e.Location) || AreaGitHub().Contains(e.Location);
                lblRodape.Cursor = clicavel ? Cursors.Hand : Cursors.Default;
            };
            lblRodape.Paint += DesenharAssinatura;

            this.Controls.Add(pnlDashboard);
            this.Controls.Add(lblRodape);
            this.Controls.Add(pnlTopo);

            pnlVista = new PainelSuave();
            pnlVista.Dock = DockStyle.Fill;
            pnlVista.BackColor = Tema.Fundo;
            pnlVista.Visible = false;
            pnlVista.MouseDown += ArrastarJanela;
            this.Controls.Add(pnlVista);
            pnlVista.BringToFront();
        }

        // ---------- telas dentro do painel ----------
        private void MostrarVista(Form tela)
        {
            FecharVista();
            if (modoHud) AplicarHud(false);
            if (!Visible) AbrirPainel();

            vista = tela;
            tela.TopMost = false;
            tela.TopLevel = false;
            tela.FormClosed += delegate
            {
                if (vista != tela) return;
                vista = null;
                if (saindo || IsDisposed) return;
                pnlVista.Visible = false;
                pnlDashboard.Visible = true;
                AjustarAltura();
            };
            pnlVista.Controls.Add(tela);
            pnlDashboard.Visible = false;
            pnlVista.Visible = true;
            AjustarAltura();
            MantemNaTela();
            tela.Location = new Point(Math.Max(0, (pnlVista.ClientSize.Width - tela.Width) / 2), 0);
            tela.Show();
            this.Activate();
            tela.Focus();
        }

        private void FecharVista()
        {
            if (vista != null && !vista.IsDisposed) vista.Close();
        }

        // rodapé: link do GitHub à esquerda; bandeira (clique para trocar) e versão à direita
        private Rectangle AreaBandeira()
        {
            int lv = Tema.Medir("v" + VERSAO, lblRodape.Font).Width;
            int w = Tema.S(16), h = Tema.S(11);
            return new Rectangle(lblRodape.Width - Tema.S(16) - lv - w, (lblRodape.Height - h) / 2, w, h);
        }

        private Rectangle AreaGitHub()
        {
            if (LINK_GITHUB.Length == 0) return Rectangle.Empty;
            return new Rectangle(Tema.S(10), 0, Tema.Medir("GitHub", lblRodape.Font).Width, lblRodape.Height);
        }

        private void CliqueRodape(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            if (AreaBandeira().Contains(e.Location))
            {
                TrocarIdioma();
            }
            else if (AreaGitHub().Contains(e.Location))
            {
                if (!LINK_GITHUB.StartsWith("https://")) return;
                try
                {
                    System.Diagnostics.ProcessStartInfo psi = new System.Diagnostics.ProcessStartInfo(LINK_GITHUB);
                    psi.UseShellExecute = true;
                    System.Diagnostics.Process.Start(psi);
                }
                catch { }
            }
            else ArrastarJanela(sender, e);
        }

        private void DesenharAssinatura(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int alt = lblRodape.Height;
            string versao = "v" + VERSAO;
            int lv = Tema.Medir(versao, lblRodape.Font).Width;
            Tema.Texto(g, versao, lblRodape.Font, Tema.TextoSecundario, lblRodape.Width - Tema.S(10) - lv, 0, lv, alt, Tema.Esq);
            if (LINK_GITHUB.Length > 0)
            {
                Rectangle gh = AreaGitHub();
                Tema.Texto(g, "GitHub", lblRodape.Font, Tema.Destaque, gh.X, 0, gh.Width, alt, Tema.Esq);
            }
            DesenharBandeira(g, AreaBandeira(), cfg.Bandeira);
        }

        private static void Retangulo(Graphics g, Color c, float x, float y, float w, float h)
        {
            using (SolidBrush b = new SolidBrush(c)) g.FillRectangle(b, x, y, w, h);
        }

        private static void Disco(Graphics g, Color c, float cx, float cy, float d)
        {
            using (SolidBrush b = new SolidBrush(c)) g.FillEllipse(b, cx - d / 2f, cy - d / 2f, d, d);
        }

        // bandeiras simplificadas: Brasil, EUA, Espanha
        private static void DesenharBandeira(Graphics g, Rectangle r, int qual)
        {
            float x = r.X, y = r.Y, w = r.Width, h = r.Height;
            float cx = x + w / 2f, cy = y + h / 2f;
            switch (qual)
            {
                case 1:
                    Retangulo(g, Color.White, x, y, w, h);
                    for (int i = 0; i < 7; i += 2)
                        Retangulo(g, Color.FromArgb(178, 34, 52), x, y + i * h / 7f, w, h / 7f);
                    Retangulo(g, Color.FromArgb(60, 59, 110), x, y, w * 0.45f, h * 4f / 7f);
                    break;
                case 2:
                    Retangulo(g, Color.FromArgb(198, 11, 30), x, y, w, h);
                    Retangulo(g, Color.FromArgb(255, 196, 0), x, y + h / 4f, w, h / 2f);
                    break;
                default:
                    Retangulo(g, Color.FromArgb(0, 156, 59), x, y, w, h);
                    PointF[] losango = new PointF[]
                    {
                        new PointF(cx, y + h * 0.10f), new PointF(x + w * 0.92f, cy),
                        new PointF(cx, y + h * 0.90f), new PointF(x + w * 0.08f, cy)
                    };
                    using (SolidBrush amarelo = new SolidBrush(Color.FromArgb(255, 223, 0)))
                        g.FillPolygon(amarelo, losango);
                    Disco(g, Color.FromArgb(0, 39, 118), cx, cy, h * 0.46f);
                    break;
            }
        }

        // clique na bandeira: próximo idioma, atualizando o que já está na tela
        private void TrocarIdioma()
        {
            int anterior = I18n.Idioma;
            cfg.Bandeira = (cfg.Bandeira + 1) % 3;
            cfg.Salvar();
            I18n.Idioma = cfg.Bandeira;

            if (telaInfo != null && !telaInfo.IsDisposed) telaInfo.Close();
            if (telaConfig != null && !telaConfig.IsDisposed) telaConfig.Close();
            if (telaDoacao != null && !telaDoacao.IsDisposed) telaDoacao.Close();
            TelaInfo.LimparCache();

            TraduzirMenu(menu.Items, anterior);
            lblRodape.Text = I18n.Converter(lblRodape.Text, anterior);
            if (faixa != null) faixa.Aplicar();
            pnlTopo.Invalidate();
            pnlDashboard.Invalidate();
            lblRodape.Invalidate();
        }

        private static void TraduzirMenu(ToolStripItemCollection itens, int anterior)
        {
            foreach (ToolStripItem item in itens)
            {
                item.Text = I18n.Converter(item.Text, anterior);
                ToolStripMenuItem m = item as ToolStripMenuItem;
                if (m != null && m.HasDropDownItems) TraduzirMenu(m.DropDownItems, anterior);
            }
        }

        private void ConfigurarMenuETray()
        {
            menu = new ContextMenuStrip();
            menu.Renderer = new RendererEscuro();
            menu.Font = new Font("Segoe UI", 9f);
            menu.ShowImageMargin = false;
            menu.ShowCheckMargin = true;

            menu.Items.Add(I18n.T("Abrir painel"), null, delegate { AbrirPainel(); });
            menu.Items.Add(I18n.T("Configurações"), null, delegate { AbrirConfig(); });
            menu.Items.Add(I18n.T("Informações do sistema (CPU, placa, memória...)"), null, delegate { AbrirInfo(); });
            menu.Items.Add(I18n.T("\u2764  Apoiar o projeto (doação)"), null, delegate { AbrirDoacao(); });
            menu.Items.Add(new ToolStripSeparator());

            miFaixa = new ToolStripMenuItem(I18n.T("Mostrar faixa na barra de tarefas"));
            miFaixa.Click += delegate
            {
                cfg.FaixaVisivel = !cfg.FaixaVisivel;
                cfg.Salvar();
                if (faixa != null) faixa.Verificar();
            };
            menu.Items.Add(miFaixa);

            miMouse = new ToolStripMenuItem(I18n.T("Faixa ignora o mouse (cliques passam por baixo)"));
            miMouse.Click += delegate
            {
                cfg.FaixaIgnoraMouse = !cfg.FaixaIgnoraMouse;
                cfg.Salvar();
                if (faixa != null) faixa.IgnorarMouse = cfg.FaixaIgnoraMouse;
            };
            menu.Items.Add(miMouse);

            menu.Items.Add(I18n.T("Recolocar faixa ao lado da bandeja"), null, delegate
            {
                cfg.FaixaPersonalizada = false;
                cfg.PosicaoFaixa = 0;
                cfg.Salvar();
                if (faixa != null) faixa.Posicionar();
            });
            menu.Items.Add(new ToolStripSeparator());

            menu.Items.Add(I18n.T("Limpar memória RAM agora (duplo clique na faixa)"), null, delegate { LimparRam(); });

            miLimparInicio = new ToolStripMenuItem(I18n.T("Limpar a RAM ao iniciar o programa"));
            miLimparInicio.Click += delegate
            {
                cfg.LimparAoIniciar = !cfg.LimparAoIniciar;
                cfg.Salvar();
            };
            menu.Items.Add(miLimparInicio);

            miInicio = new ToolStripMenuItem(I18n.T("Iniciar com o Windows (administrador)"));
            miInicio.Click += delegate { DefinirIniciarComWindows(!IniciarComWindowsAtivo()); };
            menu.Items.Add(miInicio);
            menu.Items.Add(new ToolStripSeparator());

            miOverlay = new ToolStripMenuItem(I18n.T("Overlay em tela cheia (jogos)"));
            miOverlay.Click += delegate
            {
                cfg.OverlayTelaCheia = !cfg.OverlayTelaCheia;
                cfg.Salvar();
                if (faixa != null) faixa.Verificar();
            };
            menu.Items.Add(miOverlay);

            miFps = new ToolStripMenuItem(I18n.T("Mostrar FPS no overlay (PresentMon.exe + Administrador)"));
            miFps.Click += delegate
            {
                cfg.MostrarFps = !cfg.MostrarFps;
                cfg.Salvar();
                if (faixa != null) faixa.Verificar();
            };
            menu.Items.Add(miFps);

            miCantos = new ToolStripMenuItem(I18n.T("Canto do overlay"));
            miCantos.DropDown.Renderer = new RendererEscuro();
            miCantos.DropDown.Font = new Font("Segoe UI", 9f);
            string[] nomesCantos = new string[] { I18n.T("Superior esquerdo"), I18n.T("Superior direito"), I18n.T("Inferior esquerdo"), I18n.T("Inferior direito") };
            for (int i = 0; i < nomesCantos.Length; i++)
            {
                int idx = i;
                ToolStripMenuItem it = new ToolStripMenuItem(nomesCantos[i]);
                it.Click += delegate
                {
                    cfg.OverlayCanto = idx;
                    cfg.Salvar();
                    if (faixa != null) faixa.Verificar();
                };
                miCantos.DropDownItems.Add(it);
            }
            menu.Items.Add(miCantos);
            menu.Items.Add(new ToolStripSeparator());

            miHud = new ToolStripMenuItem(I18n.T("Modo HUD transparente (Ctrl+Alt+F8)"));
            miHud.Click += delegate { AlternarHud(); };
            menu.Items.Add(miHud);

            miFixar = new ToolStripMenuItem(I18n.T("Manter painel sempre visível"));
            miFixar.Click += delegate { AlternarFixar(); };
            menu.Items.Add(miFixar);

            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(I18n.T("Sair"), null, delegate { Sair(); });

            menu.Opening += delegate
            {
                miFaixa.Checked = cfg.FaixaVisivel;
                miMouse.Checked = cfg.FaixaIgnoraMouse;
                miHud.Checked = modoHud;
                miFixar.Checked = fixada;
                miOverlay.Checked = cfg.OverlayTelaCheia;
                miLimparInicio.Checked = cfg.LimparAoIniciar;
                miInicio.Checked = IniciarComWindowsAtivo();
                miFps.Checked = cfg.MostrarFps;
                for (int i = 0; i < miCantos.DropDownItems.Count; i++)
                    ((ToolStripMenuItem)miCantos.DropDownItems[i]).Checked = (cfg.OverlayCanto == i);
            };

            trayIcon = new NotifyIcon();
            trayIcon.Icon = this.Icon;
            trayIcon.Text = "System Monitor";
            trayIcon.ContextMenuStrip = menu;
            trayIcon.Visible = true;
            trayIcon.MouseClick += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) AlternarPainel();
            };
        }

        // ---------- iniciar com o Windows (mesma chave usada pelo instalador) ----------
        private const string CHAVE_RUN = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string NOME_RUN = "SystemMonitor";

        // Inicialização por Tarefa Agendada, para o app abrir como administrador a cada login.
        // Criar ou remover a tarefa pede confirmação do Windows (UAC) uma vez.
        private const string NOME_TAREFA = "MeuMonitorNativo";

        private bool IniciarComWindowsAtivo()
        {
            if (Schtasks("/query /tn \"" + NOME_TAREFA + "\"", false)) return true;
            // modo antigo (chave Run, sem administrador)
            try
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(CHAVE_RUN, false))
                    return k != null && k.GetValue(NOME_RUN) != null;
            }
            catch { return false; }
        }

        private void DefinirIniciarComWindows(bool ligar)
        {
            if (ligar)
            {
                if (CriarTarefaInicio()) RemoverChaveRun();
                return;
            }
            if (Schtasks("/query /tn \"" + NOME_TAREFA + "\"", false) &&
                !Schtasks("/delete /tn \"" + NOME_TAREFA + "\" /f", true)) return;
            RemoverChaveRun();
        }

        private void RemoverChaveRun()
        {
            try
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(CHAVE_RUN, true))
                {
                    if (k != null) k.DeleteValue(NOME_RUN, false);
                }
            }
            catch { }
        }

        private bool CriarTarefaInicio()
        {
            string arquivo = null;
            try
            {
                string usuario = System.Security.SecurityElement.Escape(System.Security.Principal.WindowsIdentity.GetCurrent().Name);
                string exe = System.Security.SecurityElement.Escape(Application.ExecutablePath);
                string pasta = System.Security.SecurityElement.Escape(Application.StartupPath);
                // sem limite de tempo e funcionando também na bateria
                string xml =
                    "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                    "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                    "<Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + usuario + "</UserId></LogonTrigger></Triggers>\r\n" +
                    "<Principals><Principal id=\"Author\"><UserId>" + usuario + "</UserId>" +
                    "<LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>\r\n" +
                    "<Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>" +
                    "<DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>" +
                    "<StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>" +
                    "<ExecutionTimeLimit>PT0S</ExecutionTimeLimit></Settings>\r\n" +
                    "<Actions Context=\"Author\"><Exec><Command>" + exe + "</Command>" +
                    "<WorkingDirectory>" + pasta + "</WorkingDirectory></Exec></Actions>\r\n" +
                    "</Task>";
                arquivo = System.IO.Path.GetTempFileName();
                System.IO.File.WriteAllText(arquivo, xml, System.Text.Encoding.Unicode);
                return Schtasks("/create /tn \"" + NOME_TAREFA + "\" /xml \"" + arquivo + "\" /f", true);
            }
            catch { return false; }
            finally
            {
                try { if (arquivo != null) System.IO.File.Delete(arquivo); }
                catch { }
            }
        }

        private static bool Schtasks(string argumentos, bool comoAdmin)
        {
            try
            {
                System.Diagnostics.ProcessStartInfo psi = new System.Diagnostics.ProcessStartInfo(
                    System.IO.Path.Combine(Environment.SystemDirectory, "schtasks.exe"), argumentos);
                psi.WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden;
                psi.UseShellExecute = comoAdmin;
                psi.CreateNoWindow = true;
                if (comoAdmin) psi.Verb = "runas";
                using (System.Diagnostics.Process proc = System.Diagnostics.Process.Start(psi))
                {
                    if (!proc.WaitForExit(30000)) return false;
                    return proc.ExitCode == 0;
                }
            }
            catch { return false; }   // usuário recusou o UAC ou o agendador falhou
        }

        // ---------- informações do sistema ----------
        private void AbrirInfo()
        {
            if (Visible && vista is TelaInfo) { FecharVista(); return; }
            telaInfo = new TelaInfo(dados, this.ClientSize.Width, AlturaConteudo(dados));
            MostrarVista(telaInfo);
        }

        // ---------- configurações ----------
        private void AbrirConfig()
        {
            if (Visible && vista is TelaConfig) { FecharVista(); return; }
            telaConfig = new TelaConfig(cfg,
                delegate { cfg.Salvar(); if (faixa != null) faixa.Aplicar(); },
                IniciarComWindowsAtivo(),
                delegate(bool ligar) { DefinirIniciarComWindows(ligar); return IniciarComWindowsAtivo(); },
                this.ClientSize.Width);
            MostrarVista(telaConfig);
        }

        // ---------- doação ----------
        private void AbrirDoacao()
        {
            if (Visible && vista is TelaDoacao) { FecharVista(); return; }
            telaDoacao = new TelaDoacao(false, this.ClientSize.Width);
            MostrarVista(telaDoacao);
        }

        // ---------- aviso de aniversário (todos os anos) ----------
        private void VerificarAniversario()
        {
            if (saindo || faixa == null) return;
            DateTime hoje = DateTime.Now;
            bool dia = hoje.Day == Doacao.AniversarioDia && hoje.Month == Doacao.AniversarioMes;

            // o bolo fica na faixa o dia todo
            faixa.DefinirAviso(dia);

            // começou um jogo com a mensagem aberta: fecha para não atrapalhar
            if (telaAviso == null || telaAviso.IsDisposed) return;
            try
            {
                int st;
                if (Nativo.SHQueryUserNotificationState(out st) == 0 && st >= 2 && st <= 4)
                {
                    telaAviso.Close();
                    telaAviso = null;
                }
            }
            catch { }
        }

        private void AbrirAvisoAniversario()
        {
            telaDoacao = new TelaDoacao(true, this.ClientSize.Width);
            telaAviso = telaDoacao;
            MostrarVista(telaDoacao);
        }

        // ---------- limpar memória RAM ----------
        // Pede ao Windows para "enxugar" o working set dos processos (exceto o app em primeiro plano).
        // Não precisa de administrador. O efeito é temporário: o Windows devolve páginas conforme os apps precisam.
        private void LimparRam()
        {
            if (limpando) return;
            limpando = true;
            if (faixa != null) faixa.IniciarEfeitoLimpeza();
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    double antes = Nativo.RamLivreMB();
                    int pidFrente = Nativo.PidPrimeiroPlano();
                    System.Diagnostics.Process[] todos = System.Diagnostics.Process.GetProcesses();
                    foreach (System.Diagnostics.Process p in todos)
                    {
                        try
                        {
                            int id = p.Id;
                            if (id <= 4 || id == pidFrente) continue;
                            IntPtr h = Nativo.OpenProcess(Nativo.PROCESS_RAM, false, id);
                            if (h != IntPtr.Zero)
                            {
                                Nativo.EmptyWorkingSet(h);
                                Nativo.CloseHandle(h);
                            }
                        }
                        catch { }
                        finally { p.Dispose(); }
                    }
                    System.Threading.Thread.Sleep(800);
                    double depois = Nativo.RamLivreMB();
                    double liberado = depois - antes;
                    string msg = liberado >= 50
                        ? string.Format(I18n.T("Cerca de {0:F0} MB liberados. Memória livre agora: {1:F0} MB."), liberado, depois)
                        : I18n.T("A memória já estava otimizada: nada relevante para liberar.");
                    BeginInvoke(new Action(delegate
                    {
                        bool faixaVisivel = faixa != null && faixa.Visible;
                        if (faixa != null) faixa.FinalizarEfeitoLimpeza(liberado);
                        if (faixaVisivel) faixa.Avisar(msg);
                        else trayIcon.ShowBalloonTip(3000, I18n.T("Memória RAM"), msg, ToolTipIcon.Info);
                        if (leitor != null) leitor.ForcarAgora();
                    }));
                }
                catch
                {
                    try { BeginInvoke(new Action(delegate { if (faixa != null) faixa.FinalizarEfeitoLimpeza(0); })); } catch { }
                }
                finally { limpando = false; }
            });
        }

        // ---------- abrir / fechar / HUD ----------
        private void ArrastarJanela(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                Nativo.ReleaseCapture();
                Nativo.SendMessage(this.Handle, Nativo.WM_NCLBUTTONDOWN, new IntPtr(Nativo.HTCAPTION), IntPtr.Zero);
                jaPosicionado = true;
            }
        }

        private void AlternarPainel()
        {
            if (Visible) { Ocultar(); return; }
            // evita reabrir na hora quando o clique na faixa/bandeja já fechou o painel por perda de foco
            if (unchecked(Environment.TickCount - ultimaOcultacao) < 350) return;
            AbrirPainel();
        }

        private void AbrirPainel()
        {
            if (modoHud) AplicarHud(false);
            AjustarAltura();
            if (!jaPosicionado || !fixada) { PosicionarPerto(); jaPosicionado = true; }
            Show();
            this.WindowState = FormWindowState.Normal;
            this.Activate();
        }

        private void Ocultar()
        {
            ultimaOcultacao = Environment.TickCount;
            FecharVista();
            if (modoHud) AplicarHud(false);
            Hide();
        }

        private void AlternarFixar()
        {
            fixada = !fixada;
            cfg.FixarPainel = fixada;
            cfg.Salvar();
            this.TopMost = fixada || modoHud;
            btnFixar.Ativo = fixada;
            btnFixar.Invalidate();
        }

        private void AlternarHud()
        {
            if (!modoHud)
            {
                AplicarHud(true);
                if (!Visible)
                {
                    AjustarAltura();
                    if (!jaPosicionado || !fixada) { PosicionarPerto(); jaPosicionado = true; }
                    Show();
                }
            }
            else
            {
                AplicarHud(false);
            }
        }

        private void AplicarHud(bool ligar)
        {
            modoHud = ligar;
            tOlho.Enabled = ligar;
            this.Opacity = ligar ? 0.78 : 1.0;
            this.TopMost = ligar || fixada;
            AplicarBitsHud(ligar);
            if (btnHud != null) { btnHud.Ativo = ligar; btnHud.Invalidate(); }
        }

        // No HUD o mouse atravessa a janela e ela nunca rouba o foco: não atrapalha o trabalho
        private void AplicarBitsHud(bool ligar)
        {
            if (!IsHandleCreated) return;
            int ex = Nativo.GetWindowLong(Handle, Nativo.GWL_EXSTYLE);
            int bits = Nativo.WS_EX_TRANSPARENT | Nativo.WS_EX_NOACTIVATE;
            if (ligar) ex |= bits; else ex &= ~bits;
            Nativo.SetWindowLong(Handle, Nativo.GWL_EXSTYLE, ex);
        }

        private void PosicionarPerto()
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            int margem = Tema.S(8);
            int x, y;
            if (faixa != null && faixa.Visible)
            {
                Rectangle f = faixa.Bounds;
                // faixa do lado direito (perto do relógio): o painel abre encostado no canto da tela
                x = f.Left + f.Width / 2 > wa.Left + wa.Width * 2 / 3 ? wa.Right - Width - margem : f.Right - Width;
                if (f.Top >= wa.Bottom - 1) y = wa.Bottom - Height - margem;        // barra embaixo
                else if (f.Bottom <= wa.Top + 1) y = wa.Top + margem;                // barra em cima
                else if (f.Top < wa.Top + Tema.S(60)) y = f.Bottom + margem;         // faixa no topo da tela
                else y = f.Top - Height - margem;                                    // faixa flutuando
            }
            else
            {
                x = wa.Right - Width - margem;
                y = wa.Bottom - Height - margem;
            }
            x = Math.Max(wa.Left + margem, Math.Min(x, wa.Right - Width - margem));
            y = Math.Max(wa.Top + margem, Math.Min(y, wa.Bottom - Height - margem));
            this.Location = new Point(x, y);
        }

        private void Sair()
        {
            saindo = true;
            try { cfg.Salvar(); } catch { }
            if (leitor != null) leitor.Parar();
            if (fps != null) fps.Desativar(true);
            trayIcon.Visible = false;
            trayIcon.Dispose();
            if (hIconTray != IntPtr.Zero) { Nativo.DestroyIcon(hIconTray); hIconTray = IntPtr.Zero; }
            if (faixa != null) faixa.Close();
            Application.Exit();
        }

        // ---------- atualização ----------
        private void AoNovaLeitura(DadosHardware d)
        {
            try
            {
                if (IsHandleCreated && !IsDisposed)
                    BeginInvoke(new Action<DadosHardware>(AplicarLeitura), d);
            }
            catch { }
        }

        private static void Adicionar(List<double> lista, double v)
        {
            lista.Add(v);
            while (lista.Count > MAX_PONTOS) lista.RemoveAt(0);
        }

        private void AplicarLeitura(DadosHardware d)
        {
            if (IsDisposed || saindo) return;
            dados = d;
            ultimaAtualizacao = DateTime.Now;
            if (d.PlacaTempPrincipal > 0) Adicionar(histPlaca, d.PlacaTempPrincipal);
            if (d.GpuTemp > 0) Adicionar(histGpu, d.GpuTemp);

            if (faixa != null) faixa.Atualizar(d);
            if (telaInfo != null && !telaInfo.IsDisposed && telaInfo.Visible) telaInfo.AtualizarVivo(d);
            AtualizarTray(d);

            if (Visible)
            {
                int antes = Height;
                AjustarAltura();
                if (Height != antes) MantemNaTela();
                pnlTopo.Invalidate();
                pnlDashboard.Invalidate();
            }
        }

        private void MantemNaTela()
        {
            Rectangle wa = Screen.FromControl(this).WorkingArea;
            if (Bottom > wa.Bottom) Top = Math.Max(wa.Top, wa.Bottom - Height);
        }

        private void AtualizarTray(DadosHardware d)
        {
            double t = Math.Max(d.GpuTemp, d.PlacaTempPrincipal);
            double v; Color cor;
            if (t > 0) { v = t; cor = Tema.Nivel(t, 65, 82); }
            else { v = d.CpuUso; cor = Tema.Nivel(v, 65, 85); }

            try
            {
                if (faixa != null && faixa.Visible)
                {
                    // com a faixa na tela, a bandeja mostra o logo do app
                    trayIcon.Icon = this.Icon;
                    if (hIconTray != IntPtr.Zero) { Nativo.DestroyIcon(hIconTray); hIconTray = IntPtr.Zero; }
                }
                else
                {
                    // sem a faixa, mostra a temperatura em número
                    IntPtr h = IconeNumero(((int)Math.Round(v)).ToString(), cor);
                    trayIcon.Icon = Icon.FromHandle(h);
                    if (hIconTray != IntPtr.Zero) Nativo.DestroyIcon(hIconTray);
                    hIconTray = h;
                }
            }
            catch { }

            List<string> partes = new List<string>();
            partes.Add("CPU " + d.CpuUso + "%");
            partes.Add("RAM " + ((int)Math.Round(d.RamPct)) + "%");
            if (d.GpuTemp > 0) partes.Add("GPU " + ((int)Math.Round(d.GpuTemp)) + "°C");
            if (d.PlacaTempPrincipal > 0) partes.Add(I18n.T("Zona térmica ") +((int)Math.Round(d.PlacaTempPrincipal)) + "°C");
            string s = string.Join(" \u00B7 ", partes.ToArray());
            trayIcon.Text = s.Length > 63 ? s.Substring(0, 63) : s;
        }

        private static IntPtr IconeNumero(string txt, Color cor)
        {
            int tam = Math.Max(16, SystemInformation.SmallIconSize.Width);
            using (Bitmap bmp = new Bitmap(tam, tam, PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                using (GraphicsPath p = Tema.Arredondado(new RectangleF(0, 0, tam, tam), tam * 0.22f))
                using (SolidBrush b = new SolidBrush(cor))
                    g.FillPath(b, p);

                float px = txt.Length >= 3 ? tam * 0.50f : tam * 0.66f;
                using (Font f = new Font("Segoe UI", px, FontStyle.Bold, GraphicsUnit.Pixel))
                using (StringFormat sf = new StringFormat())
                using (SolidBrush bt = new SolidBrush(Color.FromArgb(10, 12, 16)))
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(txt, f, bt, new RectangleF(0, 0, tam, tam), sf);
                }
                return bmp.GetHicon();
            }
        }

        // ---------- layout ----------
        private int AlturaZonas(DadosHardware d) { return Tema.S(40) + Math.Max(1, d.PlacaZonas.Count) * Tema.S(24); }
        private int AlturaDiscos(DadosHardware d) { return Tema.S(40) + Math.Max(1, d.Discos.Count) * Tema.S(24); }

        private int AlturaConteudo(DadosHardware d)
        {
            int m = Tema.S(12), gap = Tema.S(10);
            return m + hAnel + gap + hGpu + gap + AlturaZonas(d) + gap + AlturaDiscos(d) + gap + hGraf + m;
        }

        private void AjustarAltura()
        {
            int conteudo = AlturaConteudo(dados);
            if (vista != null) conteudo = Math.Max(conteudo, vista.Height);
            int alvo = pnlTopo.Height + conteudo + lblRodape.Height + 2;
            if (this.Height != alvo) this.Height = alvo;
        }

        // ---------- desenho: barra de título ----------
        private void DesenharTopo(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            int h = pnlTopo.Height;
            int ic = Tema.S(26);
            Tema.DesenharLogo(g, new RectangleF(Tema.S(14), (h - ic) / 2f, ic, ic));

            int tx = Tema.S(14) + ic + Tema.S(10);
            int tw = pnlTopo.Width - tx - Tema.S(44) * 6;
            Tema.Texto(g, "System Monitor", fTituloApp, Tema.TextoPrincipal, tx, Tema.S(7), tw, Tema.S(20), Tema.Esq);
            string sub = ultimaAtualizacao == DateTime.MinValue
                ? I18n.T("Iniciando leitura...")
                : I18n.T("Atualizado às ") + ultimaAtualizacao.ToString("HH:mm:ss");
            Tema.Texto(g, sub, fMini, Tema.TextoSecundario, tx, Tema.S(26), tw, Tema.S(14), Tema.Esq);

            using (Pen p = new Pen(Tema.CardBorda))
                g.DrawLine(p, 0, h - 1, pnlTopo.Width, h - 1);
        }

        // ---------- desenho: cards ----------
        private void DesenharCard(Graphics g, int x, int y, int w, int h)
        {
            using (GraphicsPath p = Tema.Arredondado(new RectangleF(x + 0.5f, y + 0.5f, w - 1f, h - 1f), Tema.S(10)))
            using (SolidBrush b = new SolidBrush(Tema.Card))
            using (Pen pen = new Pen(Tema.CardBorda))
            {
                g.FillPath(b, p);
                g.DrawPath(pen, p);
            }
        }

        private void DesenharBarra(Graphics g, int x, int y, int w, int h, double pct01, Color cor)
        {
            using (GraphicsPath trilho = Tema.Arredondado(new RectangleF(x, y, w, h), h / 2f))
            using (SolidBrush bt = new SolidBrush(Tema.Trilho))
                g.FillPath(bt, trilho);

            double p = Math.Max(0, Math.Min(1, pct01));
            float lw = (float)(w * p);
            if (lw >= 1f)
            {
                lw = Math.Max(lw, h);
                for (int k = 3; k >= 1; k--)
                {
                    float f = Tema.S(2) * k;
                    using (GraphicsPath halo = Tema.Arredondado(new RectangleF(x - f, y - f, lw + f * 2, h + f * 2), h / 2f + f))
                    using (SolidBrush bh = new SolidBrush(Color.FromArgb(48 - k * 12, cor)))
                        g.FillPath(bh, halo);
                }
                using (GraphicsPath fill = Tema.Arredondado(new RectangleF(x, y, lw, h), h / 2f))
                using (SolidBrush bf = new SolidBrush(cor))
                    g.FillPath(bf, fill);
            }
        }

        private void DesenharCardAnel(Graphics g, int x, int y, int w, int h, string titulo,
            double valor, Color cor, string centro, string sub)
        {
            DesenharCard(g, x, y, w, h);
            Tema.Texto(g, titulo, fTitulo, Tema.Destaque, x + Tema.S(12), y + Tema.S(9), w - Tema.S(24), Tema.S(14), Tema.Esq);

            int diam = Tema.S(80);
            int ax = x + (w - diam) / 2;
            int ay = y + Tema.S(30);
            float pw = Tema.S(8);
            RectangleF r = new RectangleF(ax + pw / 2f, ay + pw / 2f, diam - pw, diam - pw);

            using (Pen trilho = new Pen(Tema.Trilho, pw))
                g.DrawEllipse(trilho, r);

            double pct = Math.Max(0, Math.Min(100, valor)) / 100.0;
            if (pct > 0.005)
            {
                // brilho neon: arcos largos e transparentes por baixo do arco principal
                for (int k = 3; k >= 1; k--)
                    using (Pen halo = new Pen(Color.FromArgb(62 - k * 14, cor), pw + Tema.S(4) * k))
                    {
                        halo.StartCap = LineCap.Round;
                        halo.EndCap = LineCap.Round;
                        if (pct >= 0.999) g.DrawEllipse(halo, r);
                        else g.DrawArc(halo, r, -90f, (float)(360.0 * pct));
                    }

                using (Pen arco = new Pen(cor, pw))
                {
                    arco.StartCap = LineCap.Round;
                    arco.EndCap = LineCap.Round;
                    if (pct >= 0.999) g.DrawEllipse(arco, r);
                    else g.DrawArc(arco, r, -90f, (float)(360.0 * pct));
                }
            }

            Tema.Texto(g, centro, fGrande, Tema.TextoPrincipal, ax, ay, diam, diam, Tema.Centro);
            Tema.Texto(g, sub, fSub, Tema.TextoSecundario, x + Tema.S(10), y + h - Tema.S(26), w - Tema.S(20), Tema.S(18), Tema.Centro);
        }

        private void DesenharEstat(Graphics g, string rotulo, string valor, int x, int y, int w)
        {
            Tema.Texto(g, rotulo, fMini, Tema.TextoSecundario, x, y, w, Tema.S(12), Tema.Esq);
            Tema.Texto(g, valor, fLinhaValor, Tema.TextoPrincipal, x, y + Tema.S(13), w, Tema.S(20), Tema.Esq);
        }

        private void DesenharLinha(Graphics g, int x, int y, int w, string nome, string valor, Color cor)
        {
            Tema.Texto(g, nome, fLinha, Tema.TextoPrincipal, x, y, w - Tema.S(80), Tema.S(22), Tema.Esq);
            Tema.Texto(g, valor, fLinhaValor, cor, x + w - Tema.S(80), y, Tema.S(80), Tema.S(22), Tema.Dir);
        }

        private void DesenharDashboard(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            DadosHardware d = dados;

            int m = Tema.S(12), gap = Tema.S(10);
            int W = pnlDashboard.ClientSize.Width - m * 2;
            int y = m;

            // --- CPU e RAM (anéis)
            int wMeio = (W - gap) / 2;
            DesenharCardAnel(g, m, y, wMeio, hAnel, I18n.T("PROCESSADOR"), d.CpuUso,
                Tema.Nivel(d.CpuUso, 65, 85), d.CpuUso + "%", d.CpuNome);
            DesenharCardAnel(g, m + wMeio + gap, y, W - wMeio - gap, hAnel, I18n.T("MEMÓRIA RAM"), d.RamPct,
                Tema.Nivel(d.RamPct, 70, 85), ((int)Math.Round(d.RamPct)) + "%",
                string.Format("{0:F1} / {1:F1} GB", d.RamUsadaGB, d.RamTotalGB));
            y += hAnel + gap;

            // --- GPU
            DesenharCard(g, m, y, W, hGpu);
            int ix = m + Tema.S(12);
            int iw = W - Tema.S(24);
            Tema.Texto(g, I18n.T("PLACA DE VÍDEO (GPU)"), fTitulo, Tema.Destaque, ix, y + Tema.S(9), iw, Tema.S(14), Tema.Esq);
            Tema.Texto(g, d.GpuNome, fNome, Tema.TextoPrincipal, ix, y + Tema.S(26), iw - Tema.S(100), Tema.S(20), Tema.Esq);
            if (d.GpuTemp > 0)
            {
                Color cg = Tema.Nivel(d.GpuTemp, 65, 82);
                Tema.Texto(g, d.GpuTemp.ToString("F1") + " °C", fValor, cg, ix + iw - Tema.S(100), y + Tema.S(20), Tema.S(100), Tema.S(28), Tema.Dir);
                int cw = iw / 3;
                DesenharEstat(g, I18n.T("USO"), d.GpuUsoPct + "%", ix, y + Tema.S(52), cw);
                DesenharEstat(g, I18n.T("COOLER"), d.GpuCoolerPct + "%", ix + cw, y + Tema.S(52), cw);
                DesenharEstat(g, I18n.T("CLOCK"), d.GpuClockMHz + " MHz", ix + cw * 2, y + Tema.S(52), cw);
                DesenharBarra(g, ix, y + hGpu - Tema.S(16), iw, Tema.S(6), d.GpuTemp / 100.0, cg);
            }
            else
            {
                string msg = string.IsNullOrEmpty(d.GpuStatusMsg) ? I18n.T("Aguardando sensores...") : I18n.T(d.GpuStatusMsg);
                Tema.Texto(g, msg, fSub, Tema.TextoSecundario, ix, y + Tema.S(54), iw, Tema.S(20), Tema.Esq);
            }
            y += hGpu + gap;

            // --- Sensores ACPI
            int hz = AlturaZonas(d);
            DesenharCard(g, m, y, W, hz);
            Tema.Texto(g, I18n.T("SENSORES PLACA-MÃE / BIOS (ACPI)"), fTitulo, Tema.Destaque, ix, y + Tema.S(9), iw, Tema.S(14), Tema.Esq);
            int yl = y + Tema.S(32);
            if (d.PlacaZonas.Count == 0)
            {
                Tema.Texto(g, I18n.T("Nenhum sensor exposto (execute como Administrador)"), fSub, Tema.TextoSecundario, ix, yl, iw, Tema.S(22), Tema.Esq);
            }
            else
            {
                foreach (KeyValuePair<string, double> z in d.PlacaZonas)
                {
                    DesenharLinha(g, ix, yl, iw, z.Key, z.Value.ToString("F1") + " °C", Tema.Nivel(z.Value, 55, 75));
                    yl += Tema.S(24);
                }
            }
            y += hz + gap;

            // --- Discos
            int hd = AlturaDiscos(d);
            DesenharCard(g, m, y, W, hd);
            Tema.Texto(g, I18n.T("ARMAZENAMENTO (S.M.A.R.T.)"), fTitulo, Tema.Destaque, ix, y + Tema.S(9), iw, Tema.S(14), Tema.Esq);
            yl = y + Tema.S(32);
            if (d.Discos.Count == 0)
            {
                string msg = string.IsNullOrEmpty(d.DiscoStatusMsg) ? I18n.T("Lendo discos...") : I18n.T(d.DiscoStatusMsg);
                Tema.Texto(g, msg, fSub, Tema.TextoSecundario, ix, yl, iw, Tema.S(22), Tema.Esq);
            }
            else
            {
                foreach (KeyValuePair<string, int> disco in d.Discos)
                {
                    DesenharLinha(g, ix, yl, iw, disco.Key, disco.Value + " °C", Tema.Nivel(disco.Value, 45, 55));
                    yl += Tema.S(24);
                }
            }
            y += hd + gap;

            // --- Histórico térmico
            DesenharGrafico(g, m, y, W, hGraf);
        }

        private void DesenharGrafico(Graphics g, int x, int y, int w, int h)
        {
            DesenharCard(g, x, y, w, h);

            double ultGpu = histGpu.Count > 0 ? histGpu[histGpu.Count - 1] : 0;
            double ultPlaca = histPlaca.Count > 0 ? histPlaca[histPlaca.Count - 1] : 0;

            Tema.Texto(g, I18n.T("HISTÓRICO TÉRMICO"), fTitulo, Tema.TextoSecundario, x + Tema.S(12), y + Tema.S(9), Tema.S(130), Tema.S(14), Tema.Esq);

            // legenda com valor atual
            string tGpu = ultGpu > 0 ? "GPU " + ultGpu.ToString("F0") + "°" : "GPU";
            string tPlaca = ultPlaca > 0 ? I18n.T("Zona térmica ") + ultPlaca.ToString("F0") + "°" : I18n.T("Zona térmica");
            int lwPlaca = Tema.Medir(tPlaca, fTitulo).Width + Tema.S(16);
            int lwGpu = Tema.Medir(tGpu, fTitulo).Width + Tema.S(16);
            int xl = x + w - Tema.S(12) - lwPlaca;
            DesenharLegenda(g, xl, y + Tema.S(9), tPlaca, Tema.Verde, lwPlaca);
            DesenharLegenda(g, xl - Tema.S(8) - lwGpu, y + Tema.S(9), tGpu, Tema.Vermelho, lwGpu);

            int labW = Tema.S(26);
            int px = x + Tema.S(12) + labW;
            int py = y + Tema.S(32);
            int pw = w - Tema.S(24) - labW;
            int ph = h - Tema.S(32) - Tema.S(12);

            using (SolidBrush bp = new SolidBrush(Tema.Plot))
                g.FillRectangle(bp, px, py, pw, ph);

            using (Pen grade = new Pen(Color.FromArgb(34, 38, 48)))
            {
                grade.DashStyle = DashStyle.Dot;
                for (int i = 1; i <= 3; i++)
                {
                    float gy = py + ph * (i / 4f);
                    g.DrawLine(grade, px, gy, px + pw, gy);
                }
            }

            Tema.Texto(g, "90°", fMini, Tema.TextoSecundario, x + Tema.S(8), py - Tema.S(6), labW - Tema.S(4), Tema.S(12), Tema.Dir);
            Tema.Texto(g, "55°", fMini, Tema.TextoSecundario, x + Tema.S(8), py + ph / 2 - Tema.S(6), labW - Tema.S(4), Tema.S(12), Tema.Dir);
            Tema.Texto(g, "20°", fMini, Tema.TextoSecundario, x + Tema.S(8), py + ph - Tema.S(6), labW - Tema.S(4), Tema.S(12), Tema.Dir);

            if (histPlaca.Count < 2 && histGpu.Count < 2)
            {
                Tema.Texto(g, I18n.T("Coletando dados..."), fSub, Tema.TextoSecundario, px, py, pw, ph, Tema.Centro);
                return;
            }

            g.SetClip(new Rectangle(px, py - Tema.S(4), pw + Tema.S(8), ph + Tema.S(8)));
            DesenharSerie(g, histPlaca, Tema.Verde, px, py, pw, ph);
            DesenharSerie(g, histGpu, Tema.Vermelho, px, py, pw, ph);
            g.ResetClip();
        }

        private void DesenharLegenda(Graphics g, int x, int y, string texto, Color cor, int largura)
        {
            using (SolidBrush b = new SolidBrush(cor))
                g.FillEllipse(b, x, y + Tema.S(4), Tema.S(7), Tema.S(7));
            Tema.Texto(g, texto, fTitulo, Tema.TextoSecundario, x + Tema.S(12), y, largura - Tema.S(12), Tema.S(14), Tema.Esq);
        }

        private void DesenharSerie(Graphics g, List<double> lista, Color cor, int px, int py, int pw, int ph)
        {
            int n = lista.Count;
            if (n < 2) return;

            PointF[] pts = new PointF[n];
            float passo = (float)pw / (MAX_PONTOS - 1);
            for (int i = 0; i < n; i++)
            {
                double val = Math.Max(20.0, Math.Min(90.0, lista[i]));
                float prop = (float)((val - 20.0) / 70.0);
                pts[i] = new PointF(px + pw - (n - 1 - i) * passo, py + ph - prop * ph);
            }

            // área preenchida com degradê
            using (GraphicsPath area = new GraphicsPath())
            {
                area.AddCurve(pts, 0.35f);
                area.AddLine(pts[n - 1].X, py + ph, pts[0].X, py + ph);
                area.CloseFigure();
                using (LinearGradientBrush grad = new LinearGradientBrush(
                    new RectangleF(px, py, pw, ph), Color.FromArgb(70, cor), Color.FromArgb(0, cor), LinearGradientMode.Vertical))
                    g.FillPath(grad, area);
            }

            // linha suavizada
            using (GraphicsPath linha = new GraphicsPath())
            using (Pen pen = new Pen(cor, Tema.S(2)))
            {
                linha.AddCurve(pts, 0.35f);
                pen.LineJoin = LineJoin.Round;
                g.DrawPath(pen, linha);
            }

            // ponto atual com halo
            PointF u = pts[n - 1];
            float r = Tema.S(3);
            using (SolidBrush halo = new SolidBrush(Color.FromArgb(60, cor)))
                g.FillEllipse(halo, u.X - r * 2f, u.Y - r * 2f, r * 4f, r * 4f);
            using (SolidBrush b = new SolidBrush(cor))
                g.FillEllipse(b, u.X - r, u.Y - r, r * 2f, r * 2f);
        }
    }
}
