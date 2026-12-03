$raiz = Split-Path -Parent $PSScriptRoot
Set-Location $raiz
$archivoPids = Join-Path $env:TEMP 'convitec-sedes.pids'
$script:enlaceHub = $null

$sedes = @(
    @{ N = 1; Id = 'liberia';  Nombre = 'Liberia';  Puerto = 5001 },
    @{ N = 2; Id = 'alajuela'; Nombre = 'Alajuela'; Puerto = 5002 },
    @{ N = 3; Id = 'sanjose';  Nombre = 'San Jose'; Puerto = 5003 },
    @{ N = 4; Id = 'limon';    Nombre = 'Limon';    Puerto = 5004 }
)

function Normalizar-Host([string]$texto) {
    $t = $texto.Trim()
    if ($t -eq '' -or $t -in @('localhost', '0.0.0.0', '127.0.0.1')) { return 'localhost' }
    return $t
}

function Preguntar([string]$texto, [string]$defecto) {
    $r = Read-Host "$texto [$defecto]"
    if ([string]::IsNullOrWhiteSpace($r)) { return $defecto }
    return $r.Trim()
}

function Detener-Sedes {
    if (Test-Path $archivoPids) {
        foreach ($linea in Get-Content $archivoPids) {
            if ($linea -match '^\d+$') { cmd /c "taskkill /PID $linea /T /F >nul 2>&1" }
        }
        Remove-Item $archivoPids -Force
    }
    Get-Process -Name 'ConviTEC.Api' -ErrorAction SilentlyContinue | Stop-Process -Force
    Write-Host 'Sedes detenidas y ventanas cerradas.' -ForegroundColor Green
}

function Iniciar-Sedes {
    Write-Host ''
    Write-Host 'Modo:'
    Write-Host '  1) Local (sin RabbitMQ)'
    Write-Host '  2) Con RabbitMQ'
    $conRabbit = ((Preguntar 'Opcion' '1') -eq '2')

    $hostRabbit = 'localhost'
    if ($conRabbit) {
        $hostRabbit = Normalizar-Host (Preguntar 'IP de RabbitMQ (localhost, 127.0.0.1 o 0.0.0.0 = esta PC)' 'localhost')
        $usuario = Preguntar 'Usuario de RabbitMQ' 'guest'
        $clave = Preguntar 'Contrasena de RabbitMQ' 'guest'
        $env:CONVITEC_RABBITMQ = 'true'
        $env:CONVITEC_RABBIT_HOST = $hostRabbit
        $env:CONVITEC_RABBIT_USUARIO = $usuario
        $env:CONVITEC_RABBIT_CONTRASENA = $clave
    } else {
        $env:CONVITEC_RABBITMQ = 'false'
        Remove-Item Env:CONVITEC_RABBIT_HOST, Env:CONVITEC_RABBIT_USUARIO, Env:CONVITEC_RABBIT_CONTRASENA -ErrorAction SilentlyContinue
    }

    Write-Host ''
    Write-Host 'Sedes disponibles:'
    foreach ($s in $sedes) { Write-Host "  $($s.N)) $($s.Nombre)  (puerto $($s.Puerto))" }
    $texto = Read-Host 'Numeros separados por coma [Enter = las 4]'
    if ([string]::IsNullOrWhiteSpace($texto)) { $texto = '1,2,3,4' }

    $elegidas = @()
    foreach ($parte in ($texto -split '[,\s]+')) {
        $s = $sedes | Where-Object { "$($_.N)" -eq $parte }
        if ($s -and ($elegidas -notcontains $s)) { $elegidas += $s }
    }
    if ($elegidas.Count -eq 0) { Write-Host 'No eligio ninguna sede valida.' -ForegroundColor Yellow; return }

    $limpiar = (Preguntar 'Borrar los datos locales de esas sedes? (s/n)' 'n') -eq 's'

    $ipOtraPc = ''
    $restantes = @($sedes | Where-Object { $elegidas -notcontains $_ })
    if ($conRabbit -and $restantes.Count -gt 0) {
        $ipOtraPc = (Read-Host 'IP de la otra PC con las demas sedes (Enter si no aplica)').Trim()
    }

    if (Test-Path $archivoPids) { Detener-Sedes }

    if ($limpiar) {
        foreach ($s in $elegidas) { Remove-Item "data\sedes\$($s.Id)\*.json" -ErrorAction SilentlyContinue }
        Write-Host 'Datos locales borrados.'
    }

    Write-Host 'Compilando...'
    dotnet build src\ConviTEC.Api -v q --nologo
    if ($LASTEXITCODE -ne 0) { Write-Host 'La compilacion fallo.' -ForegroundColor Red; return }

    $ids = @()
    foreach ($s in $elegidas) {
        $args = "/k chcp 65001 >nul && title ConviTEC $($s.Nombre) && dotnet run --no-build --project src\ConviTEC.Api -- --sede $($s.Id)"
        $proc = Start-Process cmd -ArgumentList $args -WorkingDirectory $raiz -PassThru
        $ids += $proc.Id
    }
    Set-Content -Path $archivoPids -Value $ids

    $consulta = @()
    if ($ipOtraPc -ne '') {
        $ip = Normalizar-Host $ipOtraPc
        foreach ($s in $restantes) { $consulta += "$($s.Id)=$ip" }
    }
    if ($conRabbit -and $hostRabbit -ne 'localhost') { $consulta += "rabbit=$hostRabbit" }

    $enlace = "http://localhost:$($elegidas[0].Puerto)/hub.html"
    if ($consulta.Count -gt 0) { $enlace += '?' + ($consulta -join '&') }
    $script:enlaceHub = $enlace

    Write-Host ''
    Write-Host "Sedes iniciadas: $(($elegidas | ForEach-Object { $_.Nombre }) -join ', ')" -ForegroundColor Green
    Write-Host 'Hub (Ctrl+clic para abrir):'
    Write-Host "  $enlace" -ForegroundColor Cyan
    if ((Preguntar 'Abrir el hub ahora en el navegador? (s/n)' 'n') -eq 's') { Start-Process $enlace }
}

while ($true) {
    Write-Host ''
    Write-Host '=========== ConviTEC ===========' -ForegroundColor Cyan
    if ($script:enlaceHub) { Write-Host "Hub: $script:enlaceHub" -ForegroundColor Cyan }
    Write-Host '  1) Iniciar sedes'
    Write-Host '  2) Detener sedes'
    Write-Host '  3) Abrir el hub en el navegador'
    Write-Host '  4) Salir (las sedes siguen abiertas)'
    switch (Read-Host 'Opcion') {
        '1' { Iniciar-Sedes }
        '2' { Detener-Sedes }
        '3' { if ($script:enlaceHub) { Start-Process $script:enlaceHub } else { Write-Host 'Primero inicie alguna sede.' -ForegroundColor Yellow } }
        '4' { return }
    }
}