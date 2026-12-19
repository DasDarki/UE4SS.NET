#!/usr/bin/env bash
set -euo pipefail

runtime_version=10.0.16
runtime_hash=49d59abed15d08c1369a9b8b4441dc472ef95a915d38c0c1090d0b2d6b5fa9e430cf4e6a410629afeab54dac4b3b0d102ebcdc07ae3930f5954dcf8fe0c30858

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
ue4ss="$root/../RE-UE4SS"
binaries="$root/build/Game__Shipping__Win64/bin"
output="$root/artifacts/package"
cache="$root/artifacts/cache"
archive="$cache/dotnet-runtime-$runtime_version-win-x64.zip"
host="$output/ue4ss/Mods/DotNetHost"

mkdir -p "$cache"
if [[ ! -f "$archive" ]]; then
    curl -fsSL "https://builds.dotnet.microsoft.com/dotnet/Runtime/$runtime_version/dotnet-runtime-$runtime_version-win-x64.zip" -o "$archive"
fi
echo "$runtime_hash  $archive" | sha512sum --check --quiet

rm -rf "$output"
mkdir -p "$host"/{dlls,dotnet,managed,mods}
cp "$binaries/dwmapi.dll" "$output/"
cp "$binaries/UE4SS.dll" "$ue4ss/assets/UE4SS-settings.ini" "$output/ue4ss/"
cp "$root/build/native/main.dll" "$host/dlls/"
bsdtar -xf "$archive" -C "$host/dotnet"
echo "DotNetHost : 1" > "$output/ue4ss/Mods/mods.txt"

samples=(InZoi.Api HelloInZoi DeveloperTools)
if [[ -d "$root/samples/InZoi.Sdk/Generated" ]]; then
    samples+=(InZoi.Sdk)
fi
for sample in "${samples[@]}"; do
    dotnet build "$root/samples/$sample" --configuration Release --verbosity quiet --nologo
done
cp "$root/managed/UE4SS.NET/bin/Release/net10.0"/UE4SS.NET.{dll,pdb,deps.json,runtimeconfig.json} "$host/managed/"
for sample in "${samples[@]}"; do
    mkdir -p "$host/mods/$sample"
    cp "$root/samples/$sample/bin/Release/net10.0/"{"$sample.dll","$sample.pdb","$sample.deps.json",mod.json} "$host/mods/$sample/"
done

echo "Package created in $output"
