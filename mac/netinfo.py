# -*- coding: utf-8 -*-
"""获取本机(PC) 的局域网 IPv4 列表与 MAC，供生成 fixip.sh / 触发命令使用。跨平台(macOS/Linux)。"""
import re
import subprocess


def get_interfaces():
    """返回 [(ifname, ipv4, mac)]，只含有 IPv4 的接口。"""
    out = subprocess.run(['ifconfig'], capture_output=True, text=True).stdout
    res = []
    cur = mac = ip = None
    for line in out.splitlines():
        m = re.match(r'^([A-Za-z0-9_.\-]+):\s', line)
        if m:
            if cur and ip:
                res.append((cur, ip, mac))
            cur, mac, ip = m.group(1), None, None
            em = re.search(r'ether ([0-9a-f:]{17})', line)
            if em:
                mac = em.group(1)
            continue
        em = re.search(r'ether ([0-9a-f:]{17})', line)
        if em:
            mac = em.group(1)
        im = re.search(r'\binet (\d+\.\d+\.\d+\.\d+) ', line)
        if im:
            ip = im.group(1)
    if cur and ip:
        res.append((cur, ip, mac))
    return res


def _private(ip):
    """RFC1918 私有地址：10/8, 172.16-31/12, 192.168/16。"""
    p = ip.split('.')
    try:
        a, b = int(p[0]), int(p[1])
    except (ValueError, IndexError):
        return False
    if a == 10:
        return True
    if a == 172 and 16 <= b <= 31:
        return True
    if a == 192 and b == 168:
        return True
    return False


def _usable(ip):
    return not (ip.startswith('127.') or ip.startswith('169.254.') or ip == '0.0.0.0')


def primary_ip():
    """默认路由所在接口的私有 IP（最可能与车机同网段）。"""
    try:
        out = subprocess.run(['route', '-n', 'get', 'default'],
                             capture_output=True, text=True).stdout
        m = re.search(r'interface:\s*(\S+)', out)
        if m:
            ifc = m.group(1)
            for name, ip, _ in get_interfaces():
                if name == ifc and _usable(ip) and _private(ip):
                    return ip
    except Exception:
        pass
    return None


def pc_ips():
    """待尝试的 PC IPv4 列表：默认路由网卡优先，其次其它私有地址（排除公网/回环/链路本地）。"""
    allp = [ip for _, ip, _ in get_interfaces() if _usable(ip) and _private(ip)]
    prim = primary_ip()
    out = []
    if prim:
        out.append(prim)
    for ip in allp:
        if ip not in out:
            out.append(ip)
    return out


def pc_mac():
    """默认路由接口的 MAC（车机 ARP 表里能看到的那块网卡）；退而取第一个私有 IP 网卡。"""
    prim = primary_ip()
    for name, ip, mac in get_interfaces():
        if ip == prim and mac:
            return mac.lower()
    for _, ip, mac in get_interfaces():
        if _usable(ip) and _private(ip) and mac:
            return mac.lower()
    return None


def list_nics():
    """供 UI 网卡下拉：返回 [{name, ip, mac, private}]，只列有 IPv4 的网卡。"""
    out = []
    for name, ip, mac in get_interfaces():
        if not _usable(ip):
            continue
        out.append({'name': name, 'ip': ip, 'mac': (mac or '').lower(),
                    'private': _private(ip)})
    return out


if __name__ == '__main__':
    import sys
    import json
    if '--json' in sys.argv:
        print(json.dumps(list_nics(), ensure_ascii=False))
        sys.exit(0)
    print('primary:', primary_ip())
    print('IPs    :', pc_ips())
    print('MAC    :', pc_mac())
    for ifc in get_interfaces():
        print('  ', ifc)
