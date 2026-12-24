#!/bin/sh
# Root SSH 隧道已建立（127.0.0.1:2200）后，对相邻的 allplay-tesla 执行
# 全自动固件适配：提取指纹 → 编译 → 打包（可选 --deploy 部署并验收）。
# 用法: mac/allplay-auto-build.sh [--jobs 8] [--deploy] [all|build|deploy|...]
set -eu

here=$(cd "$(dirname "$0")" && pwd -P)
if [ -n "${ALLPLAY_TESLA_DIR:-}" ]; then
    repo=$ALLPLAY_TESLA_DIR
else
    repo=$(cd "$here/../.." && pwd -P)/allplay-tesla
fi

if [ ! -x "$repo/scripts/auto-build.sh" ]; then
    printf '%s\n' "找不到 $repo/scripts/auto-build.sh" >&2
    printf '%s\n' "请把 allplay-tesla 与 tesla-rootssh 放在同一级目录，或设置 ALLPLAY_TESLA_DIR=/path/to/allplay-tesla" >&2
    exit 1
fi

exec "$repo/scripts/auto-build.sh" --ssh-key "$here/ssh/id_tesla" "$@"
