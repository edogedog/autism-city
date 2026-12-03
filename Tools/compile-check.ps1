# Compiles the game's runtime and editor scripts against the installed Unity's own assemblies with the .NET SDK, without
# Unity — so code can be checked while the editor has the project open (batch mode can't run then).
# Needs the IDE project files Unity generates (Assembly-CSharp.csproj, Assembly-CSharp-Editor.csproj) in the project root.
# Usage:  powershell -ExecutionPolicy Bypass -File Tools/compile-check.ps1     (exit code 0 = both assemblies compile)
$ErrorActionPreference = "Stop"
$P = Split-Path -Parent $PSScriptRoot
$Out = Join-Path $PSScriptRoot "CompileCheck"

function New-CheckProj([string]$src, [string]$dir, [string]$asm, [string]$glob, [string]$extraRef) {
    [xml]$x = Get-Content (Join-Path $P $src)
    $ns = @{ m = "http://schemas.microsoft.com/developer/msbuild/2003" }
    $defs = (Select-Xml -Xml $x -XPath "//m:DefineConstants" -Namespace $ns | Select-Object -First 1).Node.InnerText
    $hints = Select-Xml -Xml $x -XPath "//m:Reference/m:HintPath" -Namespace $ns | ForEach-Object { $_.Node.InnerText }
    $other = Select-Xml -Xml $x -XPath "//m:Compile/@Include" -Namespace $ns | ForEach-Object { $_.Node.Value } | Where-Object { $_ -notlike "Assets\_Project\*" }
    $sb = New-Object System.Text.StringBuilder
    [void]$sb.AppendLine('<Project Sdk="Microsoft.NET.Sdk">')
    [void]$sb.AppendLine('  <PropertyGroup>')
    [void]$sb.AppendLine('    <TargetFramework>netstandard2.1</TargetFramework><LangVersion>9.0</LangVersion><NoStdLib>true</NoStdLib>')
    [void]$sb.AppendLine('    <DisableImplicitFrameworkReferences>true</DisableImplicitFrameworkReferences><EnableDefaultCompileItems>false</EnableDefaultCompileItems>')
    [void]$sb.AppendLine("    <GenerateAssemblyInfo>false</GenerateAssemblyInfo><AssemblyName>$asm</AssemblyName><Nullable>disable</Nullable>")
    [void]$sb.AppendLine('    <NoWarn>0169;USG0001;CS1701;CS1702;CS8632;MSB3245;MSB3243</NoWarn>')
    [void]$sb.AppendLine("    <DefineConstants>$defs</DefineConstants>")
    [void]$sb.AppendLine('  </PropertyGroup>')
    [void]$sb.AppendLine('  <ItemGroup>')
    [void]$sb.AppendLine("    <Compile Include=""$P\$glob"" />")
    foreach ($c in $other) { [void]$sb.AppendLine("    <Compile Include=""$P\$c"" />") }
    [void]$sb.AppendLine('  </ItemGroup>')
    [void]$sb.AppendLine('  <ItemGroup>')
    foreach ($h in $hints) {
        $path = if ([System.IO.Path]::IsPathRooted($h)) { $h } else { Join-Path $P $h }
        $n = [System.IO.Path]::GetFileNameWithoutExtension($h)
        [void]$sb.AppendLine("    <Reference Include=""$n""><HintPath>$path</HintPath><Private>false</Private></Reference>")
    }
    if ($extraRef) { [void]$sb.AppendLine("    <Reference Include=""Assembly-CSharp""><HintPath>$extraRef</HintPath><Private>false</Private></Reference>") }
    [void]$sb.AppendLine('  </ItemGroup>')
    [void]$sb.AppendLine('</Project>')
    New-Item -ItemType Directory -Force $dir | Out-Null
    [System.IO.File]::WriteAllText((Join-Path $dir "$asm.csproj"), $sb.ToString())
}

New-CheckProj "Assembly-CSharp.csproj" "$Out\runtime" "Assembly-CSharp" "Assets\_Project\Scripts\**\*.cs" ""
New-CheckProj "Assembly-CSharp-Editor.csproj" "$Out\editor" "Assembly-CSharp-Editor" "Assets\_Project\Editor\**\*.cs" "$Out\runtime\bin\Debug\netstandard2.1\Assembly-CSharp.dll"
$failed = $false
foreach ($d in @("runtime", "editor")) {
    Write-Host "== $d"
    $log = & dotnet build "$Out\$d" -nologo -v q 2>&1
    $log | Select-String -Pattern "error CS|warning CS" | ForEach-Object { ($_.Line -replace '\s*\[[^\]]*\]$', '') } | Sort-Object -Unique | ForEach-Object { Write-Host $_ }
    if ($LASTEXITCODE -ne 0) { $failed = $true; Write-Host "$d FAILED" } else { Write-Host "$d OK" }
}
if ($failed) { exit 1 } else { exit 0 }
