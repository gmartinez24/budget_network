<script setup>
import { computed } from 'vue';
import { useFinanceWorkspaceContext } from '../composables/useFinanceWorkspace';

const { refresh } = useFinanceWorkspaceContext();

const props = defineProps({
    activeTab: {
        type: String,
        required: true
    }
});

const sectionTitles = {
    overview: 'Dashboard',
    import: 'Import transactions',
    income: 'Income',
    deductions: 'Payroll deductions',
    savings: 'Saving & investing',
    accounts: 'Accounts',
    transactions: 'Transactions'
};

const title = computed(() => sectionTitles[props.activeTab] ?? 'Dashboard');
const subtitle = computed(() => props.activeTab === 'overview'
    ? `Here’s your financial overview for ${new Date().toLocaleDateString('en-US', { weekday: 'long', month: 'long', day: 'numeric', year: 'numeric' })}.`
    : 'Manage your financial workspace and keep your records up to date.');
</script>

<template>
    <header class="topbar">
        <div class="page-heading">
            <p v-if="activeTab === 'overview'" class="welcome">Good morning! <span aria-hidden="true">👋</span></p>
            <h1 v-else>{{ title }}</h1>
            <p class="page-subtitle">{{ subtitle }}</p>
        </div>
        <div class="topbar-actions">
            <span class="today-chip">{{ new Date().toLocaleDateString('en-US', { month: 'short', year: 'numeric' }) }}</span>
            <button class="icon-button" type="button" title="Refresh data" aria-label="Refresh data" @click="refresh">
                <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M20 11a8.1 8.1 0 0 0-15.5-2M4 4v5h5M4 13a8.1 8.1 0 0 0 15.5 2M20 20v-5h-5" /></svg>
            </button>
        </div>
    </header>
</template>
