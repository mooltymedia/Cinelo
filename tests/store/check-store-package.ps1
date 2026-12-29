param(
    [string]$Package,
    [string]$NextPackage,
    [string]$Program,
    [string]$OtherProgram,
    [Parameter(Mandatory)] [string]$Captures
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class StoreCheck
{
    public struct Bounds { public int Left, Top, Right, Bottom; }
    private delegate bool Visit(IntPtr window, IntPtr state);
    [DllImport("user32.dll")] private static extern bool EnumWindows(Visit visit, IntPtr state);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern int GetWindowTextLength(IntPtr window);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder name, int size);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr window, out Bounds bounds);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr window, IntPtr context, uint flags);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr window, uint message, IntPtr first, IntPtr second);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr window, int command);
    public static IntPtr[] Windows(int process, bool dialogs)
    {
        var found = new List<IntPtr>();
        EnumWindows((window, state) =>
        {
            uint owner;
            GetWindowThreadProcessId(window, out owner);
            if (owner == process && IsWindowVisible(window))
            {
                var name = new StringBuilder(64);
                GetClassName(window, name, 64);
                if (name.ToString() == "#32770" ? dialogs : !dialogs && GetWindowTextLength(window) > 0) found.Add(window);
            }
            return true;
        }, IntPtr.Zero);
        return found.ToArray();
    }
}
'@

$automation = [Windows.Automation.AutomationElement]
$settingsNames = 'Settings', 'Paramètres'
$saveNames = 'Save', 'Enregistrer'
$updateNames = 'Tell me when a new version is available', 'Prévenir quand une nouvelle version existe'
$identity = 'MooltyMedia.MooltyMovie.Test'
$Captures = (New-Item -ItemType Directory -Force $Captures).FullName
$script:throughExplorer = $true

trap {
    try {
        Add-Type -AssemblyName System.Windows.Forms
        $screen = [Windows.Forms.SystemInformation]::VirtualScreen
        $bitmap = New-Object Drawing.Bitmap $screen.Width, $screen.Height
        [Drawing.Graphics]::FromImage($bitmap).CopyFromScreen($screen.Location, [Drawing.Point]::Empty, $screen.Size)
        $bitmap.Save((Join-Path $Captures 'failure.png'))
    }
    catch {
        "Capture d'écran impossible : $_"
    }

    Get-Process MooltyMovie -ErrorAction SilentlyContinue | Select-Object Id, SessionId, MainWindowTitle, Path | Format-List
    break
}

function Wait-For([string]$What, [scriptblock]$Condition, [int]$Seconds = 60) {
    $watch = [Diagnostics.Stopwatch]::StartNew()
    while ($watch.Elapsed.TotalSeconds -lt $Seconds) {
        $result = & $Condition
        if ($result) { return $result }
        Start-Sleep -Milliseconds 300
    }
    throw "Délai dépassé : $What"
}

function Assert([string]$What, $Condition) {
    if (-not $Condition) { throw "ÉCHEC : $What" }
    "OK : $What"
}

function Get-MooltyMovie { @(Get-Process MooltyMovie -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$script:folder\*" }) }

function Start-MooltyMovie {
    if (-not $Package) { Start-Process $Program; return }
    if ($script:throughExplorer) { Start-Process explorer.exe "shell:AppsFolder\$($script:family)!MooltyMovie"; return }
    Invoke-CommandInDesktopPackage -PackageFamilyName $script:family -AppId MooltyMovie -Command "$script:folder\MooltyMovie.exe"
}

function Get-Elements($Root, [string]$Type) {
    $condition = New-Object Windows.Automation.PropertyCondition $automation::ControlTypeProperty, ([Windows.Automation.ControlType]::$Type)
    @($Root.FindAll('Descendants', $condition))
}

function Wait-Window([int]$Not = 0) {
    $process = Wait-For 'la fenêtre de MooltyMovie' {
        Get-MooltyMovie | Where-Object { $_.Id -ne $Not -and [StoreCheck]::Windows($_.Id, $false).Count -gt 0 } | Select-Object -First 1
    }
    $root = $automation::FromHandle([StoreCheck]::Windows($process.Id, $false)[0])
    Wait-For 'un duel' { Get-Elements $root 'Button' | Where-Object { $_.Current.Name -in $settingsNames -and $_.Current.IsEnabled } } | Out-Null
    Start-Sleep 3
    $process
}

function Get-MainWindow($Process) { [StoreCheck]::Windows($Process.Id, $false)[-1] }

function Get-Root($Process) { $automation::FromHandle((Get-MainWindow $Process)) }

function Get-Texts($Root) { Get-Elements $Root 'Text' | ForEach-Object { $_.Current.Name } }

function Save-Capture([IntPtr]$Window, [string]$Name) {
    $bounds = New-Object StoreCheck+Bounds
    [StoreCheck]::GetWindowRect($Window, [ref]$bounds) | Out-Null
    $bitmap = New-Object Drawing.Bitmap ($bounds.Right - $bounds.Left), ($bounds.Bottom - $bounds.Top)
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    $context = $graphics.GetHdc()
    [StoreCheck]::PrintWindow($Window, $context, 2) | Out-Null
    $graphics.ReleaseHdc($context)
    $graphics.Dispose()
    $bitmap.Save((Join-Path $Captures "$Name.png"))
    $bitmap.Dispose()
}

function Invoke-Button($Root, [string[]]$Names) {
    $button = Get-Elements $Root 'Button' | Where-Object { $_.Current.Name -in $Names } | Select-Object -First 1
    if (-not $button) { throw "Bouton absent : $Names" }
    $button.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
}

function Assert-Duels($Process, [string]$When) {
    $texts = Get-Texts (Get-Root $Process)
    Assert "le duel joué est là, $When" (@($texts | Where-Object { $_ -match '^1 duel\b' }).Count -gt 0)
}

function Close-MooltyMovie($Process) {
    [StoreCheck]::PostMessage((Get-MainWindow $Process), 0x10, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
    if (-not $Process.WaitForExit(15000)) { throw 'MooltyMovie ne se ferme pas.' }
}

if ($Package) {
    Add-AppxPackage $Package
    $installed = Get-AppxPackage $identity
    $script:family = $installed.PackageFamilyName
    $script:folder = $installed.InstallLocation
    $data = "$env:LOCALAPPDATA\Packages\$family\LocalState"
    Assert "installé en version $($installed.Version)" $installed
}
else {
    $script:folder = Split-Path $Program -Parent
    $data = $folder
}

Start-MooltyMovie
if ($Package) {
    try {
        Wait-For 'le lancement par le menu Démarrer' { (Get-MooltyMovie).Count -gt 0 } 30 | Out-Null
    }
    catch {
        "ATTENTION : lancement par le menu Démarrer impossible ici, lancement direct dans le paquet."
        $script:throughExplorer = $false
        Start-MooltyMovie
    }
}

$process = Wait-Window
Assert 'la base est dans le dossier prévu' (Test-Path "$data\mooltymovie.db")
Assert 'les réglages sont dans le dossier prévu' (Test-Path "$data\config.json")
if ($Package) { Assert 'rien dans AppData\Local\MooltyMedia' (-not (Test-Path "$env:LOCALAPPDATA\MooltyMedia\MooltyMovie")) }
Save-Capture (Get-MainWindow $process) '1-start'

$root = Get-Root $process
$movie = Get-Elements $root 'Button' | Where-Object { $_.Current.BoundingRectangle.Height -gt 150 } | Select-Object -First 1
$movie.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
Start-Sleep 6
Assert-Duels $process 'après le choix'
Save-Capture (Get-MainWindow $process) '2-duel'

Start-MooltyMovie
Start-Sleep 5
Assert 'une seule fenêtre après un deuxième lancement' (@(Get-MooltyMovie).Count -eq 1)

if ($OtherProgram) {
    $window = Get-MainWindow $process
    [StoreCheck]::ShowWindow($window, 6) | Out-Null
    Start-Sleep 1
    Assert 'la fenêtre est réduite' ([StoreCheck]::IsIconic($window))
    $other = Start-Process $OtherProgram -PassThru
    Assert "une autre installation de MooltyMovie ne s'ouvre pas en plus" ($other.WaitForExit(15000))
    Assert 'elle ramène la fenêtre réduite' (@(Get-MooltyMovie).Count -eq 1 -and -not [StoreCheck]::IsIconic($window))
}

Invoke-Button (Get-Root $process) $settingsNames
$settings = Wait-For 'les Paramètres' { [StoreCheck]::Windows($process.Id, $false) | Where-Object { $automation::FromHandle($_).Current.Name -in $settingsNames } | Select-Object -First 1 }
Start-Sleep 2
$dialog = $automation::FromHandle($settings)
$updates = @(Get-Elements $dialog 'CheckBox' | Where-Object { $_.Current.Name -in $updateNames -and -not $_.Current.IsOffscreen })
Assert 'le réglage des mises à jour est affiché seulement hors du Store' ($updates.Count -eq $(if ($Package) { 0 } else { 1 }))
Save-Capture $settings '3-settings'

$language = Get-Elements $dialog 'ComboBox' | Select-Object -First 1
$expand = $language.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern)
$expand.Expand()
Start-Sleep 1
$other = Get-Elements $language 'ListItem' | Where-Object { -not $_.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Current.IsSelected } | Select-Object -First 1
$other.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
$expand.Collapse()
Invoke-Button $dialog $saveNames
$question = Wait-For 'la question de relance' { [StoreCheck]::Windows($process.Id, $true) | Select-Object -First 1 }
[StoreCheck]::PostMessage($question, 0x111, [IntPtr]6, [IntPtr]::Zero) | Out-Null
$previous = $process.Id
$process = Wait-Window $previous
Assert 'MooltyMovie a redémarré, une seule fois' (@(Get-MooltyMovie).Count -eq 1 -and $process.Id -ne $previous)
Assert-Duels $process "après le changement de langue"
Save-Capture (Get-MainWindow $process) '4-other-language'
Close-MooltyMovie $process

if ($OtherProgram) {
    $other = Start-Process $OtherProgram -PassThru
    Wait-For "la fenêtre de l'autre installation" { [StoreCheck]::Windows($other.Id, $false).Count -gt 0 } | Out-Null
    Start-Sleep 3
    Start-MooltyMovie
    Start-Sleep 5
    Assert "MooltyMovie ne s'ouvre pas en plus d'une autre installation" (@(Get-MooltyMovie).Count -eq 0 -and -not $other.HasExited)
    Close-MooltyMovie $other
}

if ($NextPackage) {
    Add-AppxPackage $NextPackage
    $installed = Get-AppxPackage $identity
    $script:folder = $installed.InstallLocation
    Start-MooltyMovie
    $process = Wait-Window
    Assert "mis à jour en version $($installed.Version)" $installed
    Assert-Duels $process 'après la mise à jour'
    Close-MooltyMovie $process
}

if ($Package) {
    $copies = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'MooltyMovie'
    Remove-AppxPackage (Get-AppxPackage $identity).PackageFullName
    Wait-For 'la désinstallation complète' { -not (Get-AppxPackage $identity) -and -not (Test-Path "$data\mooltymovie.db") } | Out-Null
    Assert 'désinstallé, la copie automatique est restée dans les Documents' (@(Get-ChildItem "$copies\*.mooltymovie-backup").Count -eq 1)

    Add-AppxPackage $(if ($NextPackage) { $NextPackage } else { $Package })
    $script:folder = (Get-AppxPackage $identity).InstallLocation
    Start-MooltyMovie
    $offer = Wait-For 'la proposition de reprendre la copie' { Get-MooltyMovie | ForEach-Object { [StoreCheck]::Windows($_.Id, $true) } | Select-Object -First 1 }
    Save-Capture $offer '5-restore'
    [StoreCheck]::PostMessage($offer, 0x111, [IntPtr]6, [IntPtr]::Zero) | Out-Null
    $process = Wait-Window
    Assert-Duels $process 'après une réinstallation'
    Save-Capture (Get-MainWindow $process) '6-restored'
    Close-MooltyMovie $process
    Remove-AppxPackage (Get-AppxPackage $identity).PackageFullName
}
