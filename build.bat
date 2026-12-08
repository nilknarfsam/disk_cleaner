@echo off
title Build Limpador USB (.NET 9 WPF)
echo Compilando executavel C# standalone...

dotnet publish Limpador_USB.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o dist\

echo.
if exist dist\Limpador_USB.exe (
    echo Build concluido com sucesso!
    if not exist dist\LIMPADOR_USB mkdir dist\LIMPADOR_USB
    copy /Y dist\Limpador_USB.exe dist\LIMPADOR_USB\ >nul
    copy /Y LEIA-ME.txt dist\LIMPADOR_USB\ >nul
    echo Pasta pronta para distribuir: dist\LIMPADOR_USB
) else (
    echo Ocorreu uma falha ao gerar o executavel.
)
pause
