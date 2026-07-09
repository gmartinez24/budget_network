<script setup>
defineProps({
    activeTab: {
        type: String,
        required: true
    }
});

defineEmits(['select']);

const tabs = [
    { key: 'overview', label: 'Overview' },
    { key: 'import', label: 'Import' },
    { key: 'income', label: 'Income' },
    { key: 'deductions', label: 'Deductions' },
    { key: 'savings', label: 'Saving/Investing' },
    { key: 'accounts', label: 'Accounts' },
    { key: 'transactions', label: 'Transactions' }
];
</script>

<template>
    <nav class="tabbar" aria-label="Workspace sections">
        <button
            v-for="tab in tabs"
            :key="tab.key"
            class="tab-button"
            type="button"
            :class="{ active: activeTab === tab.key }"
            @click="$emit('select', tab.key)">
            {{ tab.label }}
        </button>
    </nav>
</template>
