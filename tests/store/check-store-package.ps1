param(
    [string]$Package,
    [string]$NextPackage,
    [string]$Program,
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
$identity = 'MooltyMedia.Cinelo.Test'
New-Item -ItemType Directory -Force $Captures | Out-Null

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

function Get-Cinelo { @(Get-Process Cinelo -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$script:folder\*" }) }

function Start-Cinelo {
    if ($Package) { Start-Process explorer.exe "shell:AppsFolder\$script:family!Cinelo" } else { Start-Process $Program }
}

function Get-Elements($Root, [string]$Type) {
    $condition = New-Object Windows.Automation.PropertyCondition $automation::ControlTypeProperty, ([Windows.Automation.ControlType]::$Type)
    @($Root.FindAll('Descendants', $condition))
}

function Wait-Window([int]$Not = 0) {
    $process = Wait-For 'la fenêtre de Cinelo' {
        Get-Cinelo | Where-Object { $_.Id -ne $Not -and [StoreCheck]::Windows($_.Id, $false).Count -gt 0 } | Select-Object -First 1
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

function Close-Cinelo($Process) {
    [StoreCheck]::PostMessage((Get-MainWindow $Process), 0x10, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
    if (-not $Process.WaitForExit(15000)) { throw 'Cinelo ne se ferme pas.' }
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

Start-Cinelo
$process = Wait-Window
Assert 'la base est dans le dossier prévu' (Test-Path "$data\cinelo.db")
Assert 'les réglages sont dans le dossier prévu' (Test-Path "$data\config.json")
if ($Package) { Assert 'rien dans AppData\Local\MooltyMedia' (-not (Test-Path "$env:LOCALAPPDATA\MooltyMedia\Cinelo")) }
Save-Capture (Get-MainWindow $process) '1-start'

$root = Get-Root $process
$movie = Get-Elements $root 'Button' | Where-Object { $_.Current.BoundingRectangle.Height -gt 300 } | Select-Object -First 1
$movie.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
Start-Sleep 6
Assert-Duels $process 'après le choix'
Save-Capture (Get-MainWindow $process) '2-duel'

Start-Cinelo
Start-Sleep 5
Assert 'une seule fenêtre après un deuxième lancement' (@(Get-Cinelo).Count -eq 1)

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
Assert 'Cinelo a redémarré, une seule fois' (@(Get-Cinelo).Count -eq 1 -and $process.Id -ne $previous)
Assert-Duels $process "après le changement de langue"
Save-Capture (Get-MainWindow $process) '4-other-language'
Close-Cinelo $process

if ($NextPackage) {
    Add-AppxPackage $NextPackage
    $installed = Get-AppxPackage $identity
    $script:folder = $installed.InstallLocation
    Start-Cinelo
    $process = Wait-Window
    Assert "mis à jour en version $($installed.Version)" $installed
    Assert-Duels $process 'après la mise à jour'
    Close-Cinelo $process
}

if ($Package) {
    Remove-AppxPackage (Get-AppxPackage $identity).PackageFullName
    Assert 'désinstallé, sans rien laisser' (-not (Get-AppxPackage $identity) -and -not (Test-Path "$data\cinelo.db"))
}
