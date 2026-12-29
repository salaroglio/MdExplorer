<#
  Misura l'avvio di MdExplorer su Windows dall'esterno: dal clic alla prima finestra con qualcosa dentro.
  Non modifica e non installa niente. Non salva immagini dello schermo: ne confronta i colori in memoria.

  Uso, da Windows PowerShell:
    powershell -ExecutionPolicy Bypass -File misura-avvio.ps1
    powershell -ExecutionPolicy Bypass -File misura-avvio.ps1 -Volte 5

  I risultati si aggiungono a misura-avvio.csv, accanto allo script.
  Solo caratteri ASCII: PowerShell 5.1 legge male gli accenti di un file senza BOM.
#>
param([int]$Volte = 3, [int]$AttesaMassimaSecondi = 90)

$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSVersion.Major -gt 5) {
    Write-Host "Serve Windows PowerShell 5.1: lancia lo script con 'powershell', non con 'pwsh'."
    exit 1
}

$sorgente = @'
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

public class EsitoAvvio
{
    public bool GiaAcceso;
    public string Problema;
    public DateTime? Clic, Processo, Finestra, Vista, Contenuto;
}

public static class MisuraAvvio
{
    delegate bool EnumProc(IntPtr h, IntPtr p);
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr p);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int n);
    [DllImport("kernel32.dll")] static extern void GetSystemTimePreciseAsFileTime(out long t);
    [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint ms);
    [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint ms);

    public const int Colonne = 100, Righe = 75;

    static DateTime Ora() { long t; GetSystemTimePreciseAsFileTime(out t); return DateTime.FromFileTimeUtc(t); }

    class Foto { public DateTime Fine; public int X, Y, W, H; public int[] Punti; }

    static Foto Scatta(int x, int y, int w, int h)
    {
        using (var b = new Bitmap(w, h, PixelFormat.Format32bppRgb))
        {
            using (var g = Graphics.FromImage(b)) g.CopyFromScreen(x, y, 0, 0, new Size(w, h));
            var d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            try
            {
                var p = new int[w * h];
                for (int r = 0; r < h; r++) Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)r * d.Stride), p, r * w, w);
                return new Foto { Fine = Ora(), X = x, Y = y, W = w, H = h, Punti = p };
            }
            finally { b.UnlockBits(d); }
        }
    }

    // Una griglia di punti dentro il rettangolo della finestra, lontano dai bordi. -1 = fuori dalla foto.
    static int[] Griglia(Foto f, RECT r)
    {
        var g = new int[Colonne * Righe];
        int w = r.R - r.L, h = r.B - r.T, mx = w / 20, my = h / 20;
        for (int j = 0; j < Righe; j++)
            for (int i = 0; i < Colonne; i++)
            {
                int x = r.L + mx + (int)((long)(w - 2 * mx) * i / Colonne) - f.X, y = r.T + my + (int)((long)(h - 2 * my) * j / Righe) - f.Y;
                g[j * Colonne + i] = x < 0 || y < 0 || x >= f.W || y >= f.H ? -1 : f.Punti[y * f.W + x] & 0xFFFFFF;
            }
        return g;
    }

    static bool Diversi(int a, int b)
    {
        return Math.Abs((a >> 16 & 255) - (b >> 16 & 255)) > 24 || Math.Abs((a >> 8 & 255) - (b >> 8 & 255)) > 24 || Math.Abs((a & 255) - (b & 255)) > 24;
    }

    // Tinta unita: meno dello 0,5% dei punti si stacca dal colore piu' frequente.
    public static bool TintaUnita(int[] g)
    {
        var conta = new Dictionary<int, int>();
        int piu = -1, quanti = 0, validi = 0, staccati = 0;
        foreach (var c in g)
        {
            if (c < 0) continue;
            validi++;
            int n; conta.TryGetValue(c, out n); conta[c] = ++n;
            if (n > quanti) { quanti = n; piu = c; }
        }
        if (validi == 0) return true;
        foreach (var c in g) if (c >= 0 && Diversi(c, piu)) staccati++;
        return staccati * 200 < validi;
    }

    // 0 = sullo schermo c'e' ancora quello di prima, 1 = finestra vuota, 2 = finestra con contenuto.
    public static int Giudica(int[] prima, int[] ora, bool giaVista)
    {
        int validi = 0, cambiati = 0;
        for (int i = 0; i < ora.Length; i++)
        {
            if (prima[i] < 0 || ora[i] < 0) continue;
            validi++;
            if (Diversi(prima[i], ora[i])) cambiati++;
        }
        bool unita = TintaUnita(ora), unitaPrima = TintaUnita(prima), coperta = validi > 0 && cambiati * 10 >= validi * 6;
        if (unita) return giaVista || coperta || !unitaPrima ? 1 : 0;
        return giaVista || coperta || unitaPrima ? 2 : 0;
    }

    static List<IntPtr> Finestre(HashSet<uint> pid)
    {
        var trovate = new List<IntPtr>();
        EnumWindows(delegate(IntPtr h, IntPtr p)
        {
            uint di; GetWindowThreadProcessId(h, out di);
            if (!pid.Contains(di) || !IsWindowVisible(h) || IsIconic(h)) return true;
            int nascosta; if (DwmGetWindowAttribute(h, 14, out nascosta, 4) == 0 && nascosta != 0) return true;
            var nome = new StringBuilder(64); GetClassName(h, nome, 64);
            RECT r; GetWindowRect(h, out r);
            if (nome.ToString() == "Chrome_WidgetWin_1" && r.R - r.L > 200 && r.B - r.T > 150) trovate.Add(h);
            return true;
        }, IntPtr.Zero);
        return trovate;
    }

    // I processi vivi; annota in 'nati' l'ora di nascita di quelli nuovi (la da' Windows, non il momento in cui li vediamo).
    static HashSet<uint> Processi(string nome, HashSet<uint> diPrima, Dictionary<uint, DateTime> nati)
    {
        var vivi = new HashSet<uint>();
        foreach (var p in Process.GetProcessesByName(nome))
        {
            using (p)
            {
                uint id = (uint)p.Id; vivi.Add(id);
                if (nati == null || diPrima.Contains(id) || nati.ContainsKey(id)) continue;
                try { nati[id] = p.StartTime.ToUniversalTime(); } catch (Exception) { /* gia' finito */ }
            }
        }
        return vivi;
    }

    public static EsitoAvvio Osserva(string nome, int secondi)
    {
        SetProcessDPIAware();
        var esito = new EsitoAvvio();
        var diPrima = Processi(nome, null, null);
        esito.GiaAcceso = diPrima.Count > 0;
        if (Finestre(diPrima).Count > 0) { esito.Problema = "MdExplorer ha gia' una finestra aperta: chiudila e riprova."; return esito; }

        int vx = GetSystemMetrics(76), vy = GetSystemMetrics(77), vw = GetSystemMetrics(78), vh = GetSystemMetrics(79);
        int tasto = GetSystemMetrics(23) != 0 ? 2 : 1;
        var foto = new List<Foto>();
        bool basta = false;
        // Lo schermo com'era un attimo prima che comparisse la finestra: serve a capire quando la finestra lo copre davvero.
        var fotografo = new Thread(delegate()
        {
            while (!Volatile.Read(ref basta))
            {
                try { var f = Scatta(vx, vy, vw, vh); lock (foto) { foto.Add(f); if (foto.Count > 3) foto.RemoveAt(0); } }
                catch (Exception) { /* schermo bloccato o avviso di sicurezza: si riprova */ }
                Thread.Sleep(120);
            }
        });
        fotografo.IsBackground = true;
        timeBeginPeriod(1);
        try
        {
            fotografo.Start();
            var clic = new List<DateTime>();
            var nati = new Dictionary<uint, DateTime>();
            var vivi = diPrima;
            bool giu = (GetAsyncKeyState(tasto) & 0x8000) != 0;
            var fine = Ora().AddSeconds(secondi);
            var prossimo = DateTime.MinValue;
            IntPtr finestra = IntPtr.Zero;
            while (finestra == IntPtr.Zero)
            {
                var ora = Ora();
                if (ora > fine) { esito.Problema = "Nessuna finestra di MdExplorer nel tempo previsto."; return esito; }
                bool adesso = (GetAsyncKeyState(tasto) & 0x8000) != 0;
                if (adesso && !giu && nati.Count == 0) clic.Add(ora);
                giu = adesso;
                if (ora >= prossimo) { vivi = Processi(nome, diPrima, nati); prossimo = ora.AddMilliseconds(20); }
                if (vivi.Count > 0)
                {
                    var f = Finestre(vivi);
                    if (f.Count > 0) { finestra = f[0]; esito.Finestra = Ora(); }
                }
                Thread.Sleep(2);
            }
            Volatile.Write(ref basta, true);
            Processi(nome, diPrima, nati);
            foreach (var n in nati.Values) if (!esito.Processo.HasValue || n < esito.Processo) esito.Processo = n;
            foreach (var c in clic) if (c <= (esito.Processo ?? esito.Finestra.Value)) esito.Clic = c;

            fotografo.Join(2000);
            Foto prima = null;
            lock (foto) foreach (var f in foto) if (f.Fine < esito.Finestra) prima = f;
            if (prima == null) { esito.Problema = "Lo schermo non si e' potuto leggere: manca il momento del contenuto."; return esito; }
            fine = Ora().AddSeconds(secondi);
            while (Ora() < fine)
            {
                RECT r; if (!GetWindowRect(finestra, out r)) { esito.Problema = "La finestra si e' chiusa durante la misura."; return esito; }
                var f = Scatta(r.L, r.T, Math.Max(1, r.R - r.L), Math.Max(1, r.B - r.T));
                int g = Giudica(Griglia(prima, r), Griglia(f, r), esito.Vista.HasValue);
                if (g > 0 && !esito.Vista.HasValue) esito.Vista = f.Fine;
                if (g == 2) { esito.Contenuto = f.Fine; return esito; }
                Thread.Sleep(5);
            }
            esito.Problema = "La finestra e' rimasta vuota per tutto il tempo previsto.";
            return esito;
        }
        finally { Volatile.Write(ref basta, true); timeEndPeriod(1); }
    }
}
'@
Add-Type -TypeDefinition $sorgente -ReferencedAssemblies System.Drawing

# Il primo segno di vita del nostro codice, dal log di MdExplorer: solo se e' scritto dopo il clic.
function Get-NostroCodice([datetime]$dopo) {
    $log = Join-Path $env:APPDATA 'mdexplorer\electron_main.log'
    if (-not (Test-Path $log)) { return $null }
    foreach ($riga in (Get-Content $log -Tail 1500)) {
        if ($riga -match '^\[LOG\] (\S+Z) \[Startup-time\] codice principale avviato') {
            $t = [datetime]::Parse($Matches[1], [Globalization.CultureInfo]::InvariantCulture, [Globalization.DateTimeStyles]::RoundtripKind)
            if ($t -ge $dopo) { return $t }
        }
    }
    return $null
}

function Get-Ms($da, $a) { if ($null -eq $da -or $null -eq $a) { return $null }; [int][math]::Round(($a - $da).TotalMilliseconds) }

$csv = Join-Path $PSScriptRoot 'misura-avvio.csv'
$tutte = @()
Write-Host ''
Write-Host 'Misura dell''avvio di MdExplorer. Consigli:'
Write-Host ' - sposta questa finestra in un angolo: resta visibile, ma non deve stare dove si apre MdExplorer;'
Write-Host ' - dopo il clic non toccare niente finche'' qui non leggi FATTO.'

for ($i = 1; $i -le $Volte; $i++) {
    Write-Host ''
    Write-Host "Prova $i di $Volte. Chiudi MdExplorer: del tutto (icona vicino all'orologio, Esci), oppure solo la finestra."
    Read-Host 'Premi Invio, poi aspetta la scritta VIA' | Out-Null
    Write-Host '  Preparo...'
    Start-Sleep -Milliseconds 1200
    Write-Host '  >>> VIA: avvia adesso MdExplorer con il mouse <<<' -ForegroundColor Black -BackgroundColor Green
    $e = [MisuraAvvio]::Osserva('mdexplorer', $AttesaMassimaSecondi)
    if ($e.Problema -like '*finestra aperta*') {
        Write-Host "  $($e.Problema) Questa prova non conta." -ForegroundColor Black -BackgroundColor Yellow
        $i--
        continue
    }
    Write-Host '  >>> FATTO <<<' -ForegroundColor Black -BackgroundColor Cyan

    $inizio = $e.Clic
    if ($null -eq $inizio) { $inizio = $e.Processo }
    $codice = $null
    if ($null -ne $inizio) { $codice = Get-NostroCodice $inizio }
    $r = [pscustomobject]@{
        Ora             = (Get-Date -Format 's')
        MdExplorer      = $(if ($e.GiaAcceso) { 'acceso' } else { 'chiuso' })
        ClicProcesso    = Get-Ms $e.Clic $e.Processo
        ClicCodice      = Get-Ms $e.Clic $codice
        ClicFinestra    = Get-Ms $e.Clic $e.Finestra
        ClicVista       = Get-Ms $e.Clic $e.Vista
        ClicContenuto   = Get-Ms $e.Clic $e.Contenuto
        Problema        = $(if ($e.Problema) { $e.Problema } elseif ($null -eq $e.Clic) { 'Nessun clic visto: avvio da tastiera?' } else { '' })
    }
    $tutte += $r
    $r | Export-Csv $csv -Append -NoTypeInformation -Delimiter ';' -Encoding UTF8
    if ($r.Problema) { Write-Host "  $($r.Problema)" }
}

Write-Host ''
Write-Host 'Millisecondi dal clic (dal secondo clic, se e'' doppio):'
$tutte | Format-Table MdExplorer, ClicProcesso, ClicCodice, ClicFinestra, ClicVista, ClicContenuto -AutoSize
Write-Host 'Processo = Windows ha creato mdexplorer.exe. Codice = parte il nostro programma. Finestra = Windows la segna visibile.'
Write-Host 'Vista = copre davvero lo schermo, anche vuota. Contenuto = dentro c''e'' qualcosa.'
Write-Host "Salvato in $csv"
