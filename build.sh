#!/bin/sh
# Builds the five programs of the ZX81 BASIC Toolkit with Mono, on Linux or macOS,
# compiling against the .NET Framework 4.0 reference assemblies so they only use APIs
# that exist in Windows' built-in .NET Framework (see CLAUDE.md).
#
# Needs Mono's C# compiler (mcs):
#   Ubuntu/Debian:  sudo apt install mono-devel      (or mono-complete)
#   Fedora:         sudo dnf install mono-devel
#   macOS:          the Mono .pkg from https://www.mono-project.com, or brew install mono
# The reference assemblies (a folder called 4.0-api) are found by themselves; if they
# are somewhere unusual, set MONO_REF to that folder:
#   MONO_REF=/path/to/lib/mono/4.0-api sh build.sh
set -e
cd "$(dirname "$0")"

if ! command -v mcs >/dev/null 2>&1; then
  echo "build.sh: Mono's C# compiler (mcs) wasn't found." >&2
  echo "  Install Mono: 'sudo apt install mono-devel' (Ubuntu/Debian), 'brew install mono'" >&2
  echo "  or the .pkg from https://www.mono-project.com (macOS), then run sh build.sh again." >&2
  exit 1
fi

# Follow symbolic links to the real file (macOS's readlink has no -f before macOS 12.3).
resolve() {
  f=$1
  while [ -L "$f" ]; do
    l=$(readlink "$f")
    case $l in /*) f=$l ;; *) f=$(dirname "$f")/$l ;; esac
  done
  echo "$f"
}

# Where the 4.0 reference assemblies are: MONO_REF if set, next to the mcs being used
# (Homebrew, or Mono built from source), then the usual places on Linux and macOS.
MCS=$(resolve "$(command -v mcs)")
REF=""
for d in "$MONO_REF" \
         "$(dirname "$MCS")/../lib/mono/4.0-api" \
         /usr/lib/mono/4.0-api \
         /usr/local/lib/mono/4.0-api \
         /Library/Frameworks/Mono.framework/Versions/Current/lib/mono/4.0-api \
         /opt/homebrew/lib/mono/4.0-api \
         /opt/homebrew/opt/mono/lib/mono/4.0-api \
         /usr/local/opt/mono/lib/mono/4.0-api; do
  if [ -n "$d" ] && [ -f "$d/mscorlib.dll" ]; then REF=$d; break; fi
done
if [ -z "$REF" ]; then
  echo "build.sh: Mono's .NET 4.0 reference assemblies (4.0-api/mscorlib.dll) weren't found." >&2
  echo "  On Ubuntu/Debian install mono-devel; otherwise set MONO_REF to the 4.0-api folder." >&2
  exit 1
fi

mkdir -p build
LIBS="-nostdlib -r:$REF/mscorlib.dll -r:$REF/System.dll -r:$REF/System.Core.dll"
GUI="-target:winexe -r:$REF/System.Windows.Forms.dll -r:$REF/System.Drawing.dll"
CS="mcs -langversion:5 -sdk:4 -nowarn:414,219,168"
CORE=$(ls src/Core/*.cs)
UI=$(ls src/UI/*.cs)
$CS $LIBS -out:build/zx81c.exe -main:ZX81Compiler.CliMain $CORE src/Compiler/Cli.cs
$CS $LIBS -out:build/zx81dc.exe -main:ZX81Compiler.DecompilerCli $CORE src/Decompiler/DecompilerCli.cs
$CS $LIBS $GUI -out:build/ZX81BasicCompiler.exe -main:ZX81Compiler.Program $CORE $UI src/Compiler/Cli.cs src/Compiler/MainForm*.cs
$CS $LIBS $GUI -out:build/ZX81Decompiler.exe -main:ZX81Compiler.DecompilerProgram $CORE $UI src/Decompiler/DecompilerForm*.cs
$CS $LIBS $GUI -out:build/ZX81PToolkit.exe -main:ZX81Compiler.BrowserProgram $CORE $UI src/Browser/*.cs
echo "Built: $(ls build/*.exe | tr '\n' ' ')"
echo "Run them with mono, e.g.  mono build/zx81c.exe examples/fortress.txt fortress.p"
