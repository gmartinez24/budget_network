<script setup>
defineProps({
    activeTab: {
        type: String,
        required: true
    }
});

defineEmits(['select']);

const tabs = [
    { key: 'overview', label: 'Dashboard' },
    { key: 'accounts', label: 'Accounts' },
    { key: 'transactions', label: 'Transactions' },
    { key: 'cashflow', label: 'Cash Flow' },
    { key: 'income', label: 'Income' },
    { key: 'savings', label: 'Saving/Investing' },
    { key: 'goals', label: 'Goals' },
    { key: 'import', label: 'Import CSV' }
];
</script>

<template>
    <nav class="tabbar" aria-label="Workspace sections">
        <div class="brand">
            <span class="brand-mark" aria-hidden="true">
                <svg viewBox="0 0 24 24"><path d="M5 19V9m7 10V5m7 14v-7M3 19h18" /></svg>
            </span>
            <span>FinPlan</span>
        </div>
        <p class="nav-label">Workspace</p>
        <button
            v-for="tab in tabs"
            :key="tab.key"
            class="tab-button"
            type="button"
            :class="{ active: activeTab === tab.key }"
            @click="$emit('select', tab.key)">
            <svg class="nav-icon" viewBox="0 0 24 24" aria-hidden="true">
                <template v-if="tab.key === 'overview'"><path d="M3 11.5 12 4l9 7.5"/><path d="M5.5 10v9h13v-9M9 19v-5h6v5"/></template>
                <template v-else-if="tab.key === 'accounts'"><rect x="3" y="6" width="18" height="13" rx="2"/><path d="M3 10h18M7 15h3"/></template>
                <template v-else-if="tab.key === 'transactions'"><path d="M7 7h13m0 0-3-3m3 3-3 3M17 17H4m0 0 3-3m-3 3 3 3"/></template>
                <template v-else-if="tab.key === 'cashflow'"><rect x="3" y="5" width="18" height="16" rx="2"/><path d="M8 3v4m8-4v4M3 10h18M8 14h3m-3 3h7"/></template>
                <template v-else-if="tab.key === 'income'"><path d="M12 3v18m4-14.5c0-1.4-1.8-2.5-4-2.5S8 5.1 8 6.5 9.8 9 12 9s4 1.1 4 2.5-1.8 2.5-4 2.5-4 1.1-4 2.5S9.8 19 12 19s4-1.1 4-2.5"/></template>
                <template v-else-if="tab.key === 'savings'"><path d="M4 15c4.5 0 8-3.5 8-8 4.5 0 8 3.5 8 8s-3.5 6-8 6-8-1.5-8-6Z"/><path d="M12 20v-8m0 3 4-3m-4 5-3-2"/></template>
                <template v-else-if="tab.key === 'goals'"><circle cx="12" cy="12" r="8"/><circle cx="12" cy="12" r="3"/><path d="m15 9 5-5m0 0v4m0-4h-4"/></template>
                <template v-else><path d="M12 3v12m0 0-4-4m4 4 4-4"/><path d="M4 17v3h16v-3"/></template>
            </svg>
            {{ tab.label }}
        </button>
        <div class="sidebar-spacer"></div>
        <div class="sidebar-profile">
            <span class="profile-avatar">F</span>
            <span><strong>My finances</strong><small>Personal workspace</small></span>
        </div>
    </nav>
</template>
