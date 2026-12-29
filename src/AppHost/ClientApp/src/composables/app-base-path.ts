/** Normalizes a runtime app base path to either an empty string (root) or a single slash-prefixed path without trailing slash. */
export function normalizeAppBasePath(value?: string | null): string {
	if (!value) return '';
	let base = value.trim();
	if (!base || base === '/') return '';
	if (!base.startsWith('/')) base = `/${base}`;
	base = base.replace(/\/+$/, '');
	return base === '/' ? '' : base;
}

/** Joins a path or relative URL onto the runtime base path; absolute URLs are returned unchanged. */
export function joinAppBasePath(basePath: string | null | undefined, path: string): string {
	if (!path) return normalizeAppBasePath(basePath) || '/';
	if (/^(?:https?:)?\/\//i.test(path)) return path;
	const base = normalizeAppBasePath(basePath);
	const suffix = path.startsWith('/') ? path : `/${path}`;
	return `${base}${suffix}`;
}

/** Resolves the backend API origin for deployed builds; dev mode keeps the local Nuxt/API split. */
export function resolveBackendBaseUrl(
	platform: string,
	origin: string,
	appBaseUrl: string | undefined,
	apiPort: string | number,
): string {
	if (platform === 'docker' || platform === 'desktop') {
		return `${origin}${normalizeAppBasePath(appBaseUrl)}`;
	}
	return `http://localhost:${apiPort}`;
}
