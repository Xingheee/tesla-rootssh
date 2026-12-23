#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""用本机 IP/MAC 填充 fixip.template.sh，生成车机侧 fixip.sh。"""
import os
import sys
from netinfo import pc_ips, pc_mac

HERE = os.path.dirname(os.path.abspath(__file__))


def main():
    args = sys.argv[1:]
    sel = []
    if '--nics' in args:
        i = args.index('--nics')
        if i + 1 < len(args):
            sel = args[i + 1].split()
    auto = pc_ips()
    ips = []
    for x in sel + auto:
        if x not in ips:
            ips.append(x)
    mac = pc_mac() or ''
    if not ips:
        sys.exit('[!] 没找到局域网 IPv4，检查网络连接')
    tpl_path = os.path.join(HERE, 'fixip.template.sh')
    tpl = open(tpl_path, encoding='utf-8').read()
    out = tpl.replace('__PC_IPS__', ' '.join(ips)).replace('__PC_MAC__', mac)
    dst = os.path.join(HERE, 'fixip.sh')
    open(dst, 'w', encoding='utf-8').write(out)
    os.chmod(dst, 0o755)
    print('[+] 已生成 fixip.sh')
    print('    PC_IPS =', ' '.join(ips))
    print('    PC_MAC =', mac)


if __name__ == '__main__':
    main()
