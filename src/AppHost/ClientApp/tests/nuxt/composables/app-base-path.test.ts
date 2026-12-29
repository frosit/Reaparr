import { describe, expect, test } from 'vitest';
import { joinAppBasePath, normalizeAppBasePath, resolveBackendBaseUrl } from '@/composables/app-base-path';

describe('app base path helpers', () => {
	test('Normalizes root and ingress base paths', () => {
		expect(normalizeAppBasePath(undefined)).toBe('');
		expect(normalizeAppBasePath('/')).toBe('');
		expect(normalizeAppBasePath('/api/hassio_ingress/token/')).toBe('/api/hassio_ingress/token');
		expect(normalizeAppBasePath('nested/path')).toBe('/nested/path');
	});

	test('Joins relative paths without duplicating slashes', () => {
		expect(joinAppBasePath('/', '/e')).toBe('/e');
		expect(joinAppBasePath('/api/hassio_ingress/token/', '/e')).toBe('/api/hassio_ingress/token/e');
		expect(joinAppBasePath('/prefix', 'e')).toBe('/prefix/e');
		expect(joinAppBasePath('/prefix', 'https://example.test/e')).toBe('https://example.test/e');
	});

	test('Resolves deployed builds against origin and runtime base path', () => {
		expect(resolveBackendBaseUrl('docker', 'https://ha.local', '/api/hassio_ingress/token/', '7000'))
			.toBe('https://ha.local/api/hassio_ingress/token');
		expect(resolveBackendBaseUrl('desktop', 'http://localhost:5000', '/', '5000'))
			.toBe('http://localhost:5000');
		expect(resolveBackendBaseUrl('UNKNOWN', 'http://localhost:3000', '/', '5050'))
			.toBe('http://localhost:5050');
	});
});
