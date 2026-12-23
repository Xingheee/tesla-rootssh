#!/bin/sh
# 启动 PC 端所有服务：生成 fixip.sh + HTTP:8000 + 反向SSH:2222
# 用法: ./run.sh          启动
#       ./run.sh stop     停止
cd "$(dirname "$0")" || exit 1
PY=.venv/bin/python

stop() {
    [ -f .agent.pid ] && kill "$(cat .agent.pid)" 2>/dev/null && rm -f .agent.pid
    [ -f .rev.pid ]   && kill "$(cat .rev.pid)"   2>/dev/null && rm -f .rev.pid
    # 兜底：按脚本名杀
    pkill -f "agent_server.py" 2>/dev/null
    pkill -f "rev_ssh_server.py" 2>/dev/null
    echo "[*] 已停止"
}

if [ "$1" = "stop" ]; then stop; exit 0; fi

if [ ! -x "$PY" ]; then
    echo "[!] 未找到虚拟环境，先运行："
    echo "    python3 -m venv .venv && .venv/bin/pip install asyncssh"
    exit 1
fi

stop >/dev/null 2>&1

echo "[*] 生成 fixip.sh ..."
$PY make_fixip.py || exit 1

echo "[*] 启动 agent_server.py (HTTP :8000) ..."
$PY agent_server.py >/dev/null 2>&1 & echo $! > .agent.pid

echo "[*] 启动 rev_ssh_server.py (反向SSH :2222) ..."
$PY rev_ssh_server.py >/dev/null 2>&1 & echo $! > .rev.pid

sleep 1.5
echo "[*] 当前监听:"
if command -v lsof >/dev/null 2>&1; then
    lsof -nP -iTCP:8000 -iTCP:2222 -sTCP:LISTEN 2>/dev/null | awk 'NR==1||/LISTEN/'
fi
echo ""
echo "下一步:"
echo "  1) 造盘并写入 U 盘:  sudo $PY make_usb.py --device /dev/rdiskN --yes"
echo "     (先 diskutil list 找你的 U 盘，确认是 512 字节扇区的盘)"
echo "  2) U 盘插车机 USB 口, 等 3~5 秒再拔出"
echo "  3) 隧道建立后连接:   ./connect.sh"
echo "  停止服务:            ./run.sh stop"
