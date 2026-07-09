<script setup>
import { useFinanceWorkspaceContext } from '../composables/useFinanceWorkspace';

const { refresh } = useFinanceWorkspaceContext();
</script>

<template>
    <header class="topbar">
        <div>
            <p class="eyebrow">Personal finance workspace</p>
            <h1>Budget Net Worth</h1>
        </div>
        <div class="topbar-actions">
            <button class="icon-button" type="button" title="Refresh data" aria-label="Refresh data" @click="refresh">R</button>
        </div>
    </header>
</template>
