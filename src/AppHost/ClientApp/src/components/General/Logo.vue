<template>
	<q-img
		no-spinner
		:style="{ width: props.size + 'px', height: props.size + 'px' }"
		:src="assetUrl('img/logo/reaparr-full.svg')"
		alt="Loading Reaparr" />
</template>

<script setup lang="ts">
import { joinAppBasePath } from '@composables/app-base-path';

const props = withDefaults(defineProps<{ size?: number }>(), {
	size: 128,
});
const assetUrl = (path: string) => joinAppBasePath(useRuntimeConfig().app.baseURL, path);
</script>
