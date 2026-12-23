import asyncio
import logging
import os
import asyncssh

BASE = os.path.dirname(os.path.abspath(__file__))
LOG = os.path.join(BASE, "rev_ssh.log")
HOST_KEY = os.path.join(BASE, "ssh", "host_rev_key")
AUTH_PUB_FILE = os.path.join(BASE, "ssh", "id_rev.pub")
ALLOWED_PORTS = {2200, 2201}
with open(AUTH_PUB_FILE, "r", encoding="ascii") as _f:
    AUTHORIZED_PUB = asyncssh.import_public_key(_f.read()).export_public_key()

logging.basicConfig(
    filename=LOG,
    level=logging.INFO,
    format="%(asctime)s %(levelname)s %(message)s",
    encoding="utf-8",
)

class RevSSHServer(asyncssh.SSHServer):
    def connection_made(self, conn):
        logging.info("connection made from %s", conn.get_extra_info("peername"))

    def connection_lost(self, exc):
        logging.info("connection lost: %r", exc)

    def begin_auth(self, username):
        return True

    def public_key_auth_supported(self):
        return True

    def validate_public_key(self, username, key):
        try:
            key_ok = key.export_public_key() == AUTHORIZED_PUB
        except Exception:
            key_ok = False
        ok = username == "rev" and key_ok
        logging.info("auth key user=%s ok=%s", username, ok)
        return ok

    def server_requested(self, listen_host, listen_port):
        logging.info("server_requested %s:%s", listen_host, listen_port)
        if listen_host in ("127.0.0.1", "localhost", "::1") and listen_port in ALLOWED_PORTS:
            return True
        return False

async def main():
    logging.info("starting reverse SSH server on 0.0.0.0:2222")
    await asyncssh.create_server(
        RevSSHServer,
        "0.0.0.0",
        2222,
        server_host_keys=[HOST_KEY],
        reuse_address=True,
        encoding=None,
    )
    logging.info("listening")
    await asyncio.Future()

if __name__ == "__main__":
    try:
        asyncio.run(main())
    except Exception as exc:
        logging.exception("server crashed: %s", exc)
        raise