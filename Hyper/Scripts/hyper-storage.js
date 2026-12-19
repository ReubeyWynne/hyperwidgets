window.hyperStorage = {
  load(key, fallback) {
    try {
      const value = JSON.parse(localStorage.getItem(key));
      if (
        value != null &&
        typeof value === typeof fallback &&
        Array.isArray(value) === Array.isArray(fallback)
      )
        return value;
    } catch {}
    return fallback;
  },
  save(key, value) {
    try {
      localStorage.setItem(key, JSON.stringify(value));
    } catch {}
  },
};
