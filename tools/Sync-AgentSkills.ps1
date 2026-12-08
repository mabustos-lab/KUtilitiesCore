<#
.SYNOPSIS
    Expone los skills de IA-Specs/skills/ a cada agente (OpenCode, Claude Code, Cursor, Codex y .agents) mediante enlaces.

.DESCRIPTION
    IA-Specs/skills/ es la única fuente de los skills del proyecto. Cada agente lee los
    skills de su propia carpeta, así que este script genera en cada una un enlace por
    skill que apunta a la carpeta compartida (junction en Windows; enlace simbólico
    relativo en otros sistemas):

        .opencode/skills/<skill>  ->  IA-Specs/skills/<skill>
        .claude/skills/<skill>    ->  IA-Specs/skills/<skill>
        .cursor/skills/<skill>    ->  IA-Specs/skills/<skill>
        .agents/skills/<skill>    ->  IA-Specs/skills/<skill>

    .agents/skills es la carpeta estándar que lee Codex (OpenAI) y otros agentes
    compatibles; por eso 'codex' y 'agents' sincronizan la misma carpeta (una sola vez).

    Subagentes (opcional): se enlaza la carpeta completa de definiciones de cada
    herramienta, si su fuente existe:

        .claude/agents    ->  IA-Specs/agents            (formato de Claude Code)
        .cursor/agents    ->  IA-Specs/agents            (Cursor también lee .claude/agents)
        .opencode/agents  ->  IA-Specs/agents-opencode   (formato propio de OpenCode)
        .codex/agents     ->  IA-Specs/agents-codex      (archivos TOML de Codex)

    OpenCode usa otro frontmatter (description, mode) y Codex usa TOML (name,
    description, developer_instructions), por eso cada uno mantiene su propia carpeta
    fuente, con el mismo cuerpo que la de Claude. Si la carpeta de agentes de una
    herramienta ya existe como carpeta real, se informa como advertencia y no se toca.

    Para cada agente:
    - Crea la carpeta skills si no existe, siempre como carpeta real (nunca como enlace).
      Si ya existe como enlace, no sincroniza ese agente y lo informa como advertencia.
    - Crea los enlaces que falten.
    - Corrige los enlaces que apuntan a otro destino.
    - Elimina los enlaces huérfanos (cuyo skill ya no existe). Solo borra el enlace,
      nunca el contenido.
    - No toca carpetas reales dentro de la carpeta del agente: las informa como advertencia.

    Un skill es toda carpeta de IA-Specs/skills/ que contenga un SKILL.md (se omiten las
    carpetas ocultas, como .openspec-target).

    No requiere permisos de administrador. Es idempotente: se puede ejecutar tantas
    veces como se quiera. Ver docs/development_guide.md y ADR-003.

.PARAMETER Agents
    Agentes a sincronizar: opencode, claude, cursor, codex, agents. Por defecto, todos.
    'codex' sincroniza .agents/skills (igual que 'agents') y además .codex/agents.

.PARAMETER Quiet
    Solo muestra advertencias y errores (útil en hooks o CI).

.EXAMPLE
    .\tools\Sync-AgentSkills.ps1

.EXAMPLE
    .\tools\Sync-AgentSkills.ps1 -Agents claude, cursor

.EXAMPLE
    .\tools\Sync-AgentSkills.ps1 -Agents codex

.EXAMPLE
    .\tools\Sync-AgentSkills.ps1 -WhatIf
#>
[CmdletBinding(SupportsShouldProcess = $true)]
param(
    [ValidateSet('opencode', 'claude', 'cursor', 'codex', 'agents')]
    [string[]] $Agents = @('opencode', 'claude', 'cursor', 'codex', 'agents'),

    [switch] $Quiet
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Única fuente de los skills (ruta relativa a la raíz del repositorio, con '/').
$sourceRelativePath = 'IA-Specs/skills'

# Carpeta de skills que lee cada agente (ruta relativa a la raíz del repositorio, con '/').
$agentSkillFolders = [ordered]@{
    opencode = '.opencode/skills'
    claude   = '.claude/skills'
    cursor   = '.cursor/skills'
    codex    = '.agents/skills'   # Codex lee el estándar .agents/skills
    agents   = '.agents/skills'
}

# Subagentes (opcional): carpeta que lee cada herramienta y su fuente (rutas relativas a la raíz, con '/').
$agentDefinitionFolders = [ordered]@{
    claude   = @{ Folder = '.claude/agents';   Source = 'IA-Specs/agents' }
    cursor   = @{ Folder = '.cursor/agents';   Source = 'IA-Specs/agents' }
    opencode = @{ Folder = '.opencode/agents'; Source = 'IA-Specs/agents-opencode' }
    codex    = @{ Folder = '.codex/agents';    Source = 'IA-Specs/agents-codex' }
}

$repositoryRoot = Split-Path -Path $PSScriptRoot -Parent
$sourceRoot = Join-Path -Path $repositoryRoot -ChildPath $sourceRelativePath
$isWindowsPlatform = ($PSVersionTable.PSVersion.Major -lt 6) -or $IsWindows

function Write-Info {
    param([string] $Message)
    if (-not $Quiet) { Write-Host $Message }
}

function Test-IsLink {
    param([System.IO.FileSystemInfo] $Item)
    return [bool]($Item.Attributes -band [System.IO.FileAttributes]::ReparsePoint)
}

function Get-NormalizedPath {
    param([string] $Path)
    return [System.IO.Path]::GetFullPath($Path).TrimEnd('\', '/')
}

function Get-LinkTargetPath {
    # Devuelve la ruta absoluta a la que apunta un enlace (junction o simbólico).
    param([System.IO.FileSystemInfo] $Item)
    $rawTarget = @($Item.Target) | Select-Object -First 1
    if ([string]::IsNullOrWhiteSpace($rawTarget)) { return $null }
    if (-not [System.IO.Path]::IsPathRooted($rawTarget)) {
        $rawTarget = Join-Path -Path (Split-Path -Path $Item.FullName -Parent) -ChildPath $rawTarget
    }
    return Get-NormalizedPath -Path $rawTarget
}

function Remove-Link {
    # Borra solo el enlace, nunca el contenido del destino.
    param([System.IO.FileSystemInfo] $Item)
    if ($isWindowsPlatform) {
        [System.IO.Directory]::Delete($Item.FullName, $false)
    }
    else {
        [System.IO.File]::Delete($Item.FullName)
    }
}

function New-SkillLink {
    # Windows: junction (sin permisos de administrador). Otros sistemas: enlace simbólico relativo.
    param([string] $LinkPath, [string] $SkillName, [string] $TargetPath, [string] $RelativeTarget)
    if ($isWindowsPlatform) {
        New-Item -ItemType Junction -Path $LinkPath -Target $TargetPath | Out-Null
    }
    else {
        New-Item -ItemType SymbolicLink -Path $LinkPath -Target $RelativeTarget | Out-Null
    }
}

if (-not (Test-Path -LiteralPath $sourceRoot -PathType Container)) {
    throw "No existe la carpeta de skills compartidos: $sourceRoot"
}

# Skills de origen: carpetas con SKILL.md (se omiten archivos y carpetas ocultas).
$skills = @(Get-ChildItem -LiteralPath $sourceRoot -Directory -Force |
    Where-Object { -not $_.Name.StartsWith('.') -and (Test-Path -LiteralPath (Join-Path $_.FullName 'SKILL.md')) })

if ($skills.Count -eq 0) {
    Write-Warning "No hay skills en $sourceRelativePath (se buscan carpetas con SKILL.md): no se crea ningún enlace de skills."
}

$totalCreated = 0
$totalFixed = 0
$totalRemoved = 0
$totalUnchanged = 0
$totalWarnings = 0

# Varios agentes pueden compartir carpeta de skills (codex y agents -> .agents/skills): se sincroniza una vez.
$syncedSkillFolders = @{}

foreach ($agent in ($Agents | Select-Object -Unique)) {
    $agentRelativePath = $agentSkillFolders[$agent]
    if ($syncedSkillFolders.ContainsKey($agentRelativePath)) {
        Write-Info "[$agent] $agentRelativePath (ya sincronizada con [$($syncedSkillFolders[$agentRelativePath])])"
        continue
    }
    $syncedSkillFolders[$agentRelativePath] = $agent
    $linkRoot = Join-Path -Path $repositoryRoot -ChildPath $agentRelativePath

    # Ruta relativa desde <agente>/skills/<skill> hasta la fuente (solo para enlaces simbólicos).
    $depth = @($agentRelativePath -split '/').Count
    $relativePrefix = (1..$depth | ForEach-Object { '..' }) -join '/'

    $createdCount = 0
    $fixedCount = 0
    $removedCount = 0
    $unchangedCount = 0
    $warningCount = 0

    Write-Info "[$agent] $agentRelativePath"

    # La carpeta skills del agente siempre es una carpeta real, nunca un enlace.
    $linkRootItem = Get-Item -LiteralPath $linkRoot -Force -ErrorAction SilentlyContinue
    if ($null -eq $linkRootItem) {
        if ($PSCmdlet.ShouldProcess($linkRoot, 'Crear carpeta')) {
            New-Item -ItemType Directory -Path $linkRoot -Force | Out-Null
            Write-Info "  Carpeta creada: $agentRelativePath"
        }
    }
    elseif (Test-IsLink -Item $linkRootItem) {
        Write-Warning "[$agent] $agentRelativePath es un enlace y debe ser una carpeta real. No se sincroniza este agente; elimina el enlace (solo el enlace) y vuelve a ejecutar el script."
        $totalWarnings++
        continue
    }

    foreach ($skill in $skills) {
        $linkPath = Join-Path -Path $linkRoot -ChildPath $skill.Name
        $expectedTarget = Get-NormalizedPath -Path $skill.FullName
        $relativeTarget = "$relativePrefix/$sourceRelativePath/$($skill.Name)"
        $existingItem = Get-Item -LiteralPath $linkPath -Force -ErrorAction SilentlyContinue

        if ($null -eq $existingItem) {
            if ($PSCmdlet.ShouldProcess($linkPath, "Crear enlace a $sourceRelativePath/$($skill.Name)")) {
                New-SkillLink -LinkPath $linkPath -SkillName $skill.Name -TargetPath $skill.FullName -RelativeTarget $relativeTarget
                Write-Info "  Creado:     $($skill.Name)"
                $createdCount++
            }
            continue
        }

        if (-not (Test-IsLink -Item $existingItem)) {
            Write-Warning "[$agent] $($skill.Name): $agentRelativePath/$($skill.Name) es una carpeta real, no un enlace. No se modifica; muévela a $sourceRelativePath o elimínala si es una copia."
            $warningCount++
            continue
        }

        if ((Get-LinkTargetPath -Item $existingItem) -ieq $expectedTarget) {
            $unchangedCount++
            continue
        }

        if ($PSCmdlet.ShouldProcess($linkPath, "Corregir enlace hacia $sourceRelativePath/$($skill.Name)")) {
            Remove-Link -Item $existingItem
            New-SkillLink -LinkPath $linkPath -SkillName $skill.Name -TargetPath $skill.FullName -RelativeTarget $relativeTarget
            Write-Info "  Corregido:  $($skill.Name)"
            $fixedCount++
        }
    }

    # Enlaces huérfanos: apuntan a una carpeta que ya no existe.
    foreach ($item in @(Get-ChildItem -LiteralPath $linkRoot -Force -ErrorAction SilentlyContinue)) {
        if (-not (Test-IsLink -Item $item)) { continue }
        $targetPath = Get-LinkTargetPath -Item $item
        if ($null -eq $targetPath -or -not (Test-Path -LiteralPath $targetPath)) {
            if ($PSCmdlet.ShouldProcess($item.FullName, 'Eliminar enlace huérfano')) {
                Remove-Link -Item $item
                Write-Info "  Eliminado:  $($item.Name) (enlace huérfano)"
                $removedCount++
            }
        }
    }

    Write-Info ("  Skills: {0} | creados {1} | corregidos {2} | sin cambios {3} | huérfanos eliminados {4} | advertencias {5}" -f `
            $skills.Count, $createdCount, $fixedCount, $unchangedCount, $removedCount, $warningCount)

    $totalCreated += $createdCount
    $totalFixed += $fixedCount
    $totalRemoved += $removedCount
    $totalUnchanged += $unchangedCount
    $totalWarnings += $warningCount
}

# Subagentes (opcional): se enlaza la carpeta completa de definiciones de cada herramienta.
foreach ($agent in ($Agents | Select-Object -Unique)) {
    if (-not $agentDefinitionFolders.Contains($agent)) { continue }

    $folderRelativePath = $agentDefinitionFolders[$agent].Folder
    $agentsSourceRelative = $agentDefinitionFolders[$agent].Source
    $agentsSourceRoot = Join-Path -Path $repositoryRoot -ChildPath $agentsSourceRelative
    $agentsSourceExists = Test-Path -LiteralPath $agentsSourceRoot -PathType Container
    $folderPath = Join-Path -Path $repositoryRoot -ChildPath $folderRelativePath
    $folderItem = Get-Item -LiteralPath $folderPath -Force -ErrorAction SilentlyContinue

    if (-not $agentsSourceExists) {
        Write-Info "[$agent] Subagentes: no existe $agentsSourceRelative; no se enlaza $folderRelativePath."
        # Sin fuente: solo se limpia un enlace huérfano que haya quedado.
        if ($null -ne $folderItem -and (Test-IsLink -Item $folderItem)) {
            $orphanTarget = Get-LinkTargetPath -Item $folderItem
            if ($null -eq $orphanTarget -or -not (Test-Path -LiteralPath $orphanTarget)) {
                if ($PSCmdlet.ShouldProcess($folderItem.FullName, 'Eliminar enlace huérfano')) {
                    Remove-Link -Item $folderItem
                    Write-Info "[$agent] Eliminado:  $folderRelativePath (enlace huérfano)"
                    $totalRemoved++
                }
            }
        }
        continue
    }

    # El enlace vive en la carpeta del agente (p. ej. .claude/), un nivel menos que la ruta.
    $upLevels = @($folderRelativePath -split '/').Count - 1
    $relativeTarget = ((1..$upLevels | ForEach-Object { '..' }) -join '/') + "/$agentsSourceRelative"

    if ($null -eq $folderItem) {
        if ($PSCmdlet.ShouldProcess($folderPath, "Crear enlace a $agentsSourceRelative")) {
            $parentPath = Split-Path -Path $folderPath -Parent
            if (-not (Test-Path -LiteralPath $parentPath -PathType Container)) {
                New-Item -ItemType Directory -Path $parentPath -Force | Out-Null
            }
            New-SkillLink -LinkPath $folderPath -SkillName 'agents' -TargetPath $agentsSourceRoot -RelativeTarget $relativeTarget
            Write-Info "[$agent] Creado:     $folderRelativePath -> $agentsSourceRelative"
            $totalCreated++
        }
        continue
    }

    if (-not (Test-IsLink -Item $folderItem)) {
        Write-Warning "[$agent] $folderRelativePath es una carpeta real, no un enlace. No se modifica; mueve sus agentes a $agentsSourceRelative y elimínala."
        $totalWarnings++
        continue
    }

    if ((Get-LinkTargetPath -Item $folderItem) -ieq (Get-NormalizedPath -Path $agentsSourceRoot)) {
        $totalUnchanged++
        continue
    }

    if ($PSCmdlet.ShouldProcess($folderPath, "Corregir enlace hacia $agentsSourceRelative")) {
        Remove-Link -Item $folderItem
        New-SkillLink -LinkPath $folderPath -SkillName 'agents' -TargetPath $agentsSourceRoot -RelativeTarget $relativeTarget
        Write-Info "[$agent] Corregido:  $folderRelativePath -> $agentsSourceRelative"
        $totalFixed++
    }
}

if (@($Agents | Select-Object -Unique).Count -gt 1) {
    Write-Info ("Total: {0} agentes | creados {1} | corregidos {2} | sin cambios {3} | huérfanos eliminados {4} | advertencias {5}" -f `
            @($Agents | Select-Object -Unique).Count, $totalCreated, $totalFixed, $totalUnchanged, $totalRemoved, $totalWarnings)
}

if ($totalCreated -gt 0 -or $totalFixed -gt 0) {
    Write-Info "Si hay una sesión de agente ya abierta, recarga los skills (en Claude Code: /reload-skills; en Codex: reinicia la sesión)."
}
