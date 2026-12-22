$PluginName = 'CRC3D3.FieldJump'
$ProjectFile = 'CRC3D3.FieldJump.csproj'
$TestProject = $null
$VersionFiles = @(
    @{ Path = $ProjectFile; Pattern = '(?<=<Version>)[\d.]+(?=</Version>)' }
    @{ Path = 'Plugin.cs'; Pattern = '(?<="CRC3D3\.FieldJump", ")[\d.]+(?="\)\])' }
)
$RootFiles = @('README.md', 'THIRD-PARTY-NOTICES.md')
$RequiredPaths = @('KickboardRace.yaml', 'YamlDotNet.dll')
$DocsUrl = 'https://kidonaru.github.io/CRC3D3.Docs/plugins/field-jump'
