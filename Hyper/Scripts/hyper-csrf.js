(() => {
  const send = window.fetch.bind(window),
    header = __HEADER__,
    url = __URL__;
  let token;
  const load = () =>
    (token ??= send(url, { credentials: 'same-origin', cache: 'no-store' })
      .then((r) => (r.ok ? r.text() : Promise.reject(new Error('csrf token ' + r.status))))
      .catch((e) => {
        token = undefined;
        throw e;
      }));
  window.fetch = async (input, init) => {
    const method = (init?.method ?? (input instanceof Request ? input.method : 'GET')).toUpperCase();
    const target = new URL(input instanceof Request ? input.url : String(input), location.href);
    if (method === 'GET' || method === 'HEAD' || method === 'OPTIONS' || target.origin !== location.origin)
      return send(input, init);
    const headers = new Headers(init?.headers ?? (input instanceof Request ? input.headers : undefined));
    headers.set(header, await load());
    return send(input, { ...init, headers });
  };
})();
