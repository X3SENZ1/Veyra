import sys, asyncio, threading, json, logging

sys.dont_write_bytecode = True
logging.disable(logging.CRITICAL)
from proxy import tg_ws_proxy as server, config
from proxy.config import proxy_config as pc, parse_dc_ip_list, coerce_domain_list

_thread = None
_loop = None
_event = None

def _serve():
    global _loop, _event
    async def serve():
        global _loop, _event
        _loop = asyncio.get_running_loop()
        _event = asyncio.Event()
        if _closing.is_set():
            return
        await server._run(_event)
    try:
        asyncio.run(serve())
    finally:
        config._refresh_stop.set()
        _loop = _event = None

_closing = threading.Event()

def start_proxy(port, secret, cfg):
    global _thread
    stop_proxy()
    pc.host, pc.port, pc.secret = '127.0.0.1', port, secret
    if cfg.get('dc_ip'):
        pc.dc_redirects = parse_dc_ip_list(cfg['dc_ip'])
    pc.pool_size = min(32,max(0,int(cfg.get("pool_size",4))))
    pc.buffer_size = min(4096,max(4,int(cfg.get("buf_kb",256)))) * 1024
    pc.fallback_cfproxy = cfg.get("cfproxy",True)
    pc.cfproxy_h2_media = cfg.get("h2",True)
    pc.disable_secure = cfg.get("no_secure",False)
    pc.force_test_dc = cfg.get("force_test_dc",False)
    pc.cfproxy_user_domains = coerce_domain_list(cfg.get("cfproxy_user_domain",[])) if cfg.get("cfproxy_user_domain_enabled") else []
    pc.cfproxy_worker_domains = coerce_domain_list(cfg.get("cfproxy_worker_domain",[])) if cfg.get("cfproxy_worker_enabled") else []
    _closing.clear()
    _thread = threading.Thread(target=_serve,daemon=True,name='Veyra-Telegram')
    _thread.start()

def stop_proxy():
    global _thread
    _closing.set()
    loop, event = _loop, _event
    if loop and event:
        try:
            loop.call_soon_threadsafe(event.set)
        except RuntimeError:
            pass
    if _thread:
        _thread.join(6)
        if _thread.is_alive():
            raise TimeoutError()
        _thread = None
