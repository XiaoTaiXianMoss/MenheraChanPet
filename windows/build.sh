#!/usr/bin/env bash
# 重新生成 Windows 桌宠单文件 EXE（依赖本机已有 .NET 8 SDK + Windows Desktop 运行时）
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
python "$ROOT/tools/make_ico.py" || echo "跳过 ICO 生成，沿用现有 app.ico"
PROJECT="$ROOT/MenheraChanPet/MenheraChanPet.csproj"
PUBLISH_ARGS=(-c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=embedded)
if dotnet publish "$PROJECT" "${PUBLISH_ARGS[@]}" -o "$ROOT/dist" >/dev/null 2>&1; then
  echo "EXE: $ROOT/dist/MenheraChanPet.exe"
else
  echo "原路径被运行中的程序占用，输出到独立目录："
  dotnet publish "$PROJECT" "${PUBLISH_ARGS[@]}" -o "$ROOT/dist/release" >/dev/null
  echo "EXE: $ROOT/dist/release/MenheraChanPet.exe"
fi
