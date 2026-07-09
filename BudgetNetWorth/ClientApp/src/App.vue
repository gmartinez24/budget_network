<script setup>
import { provideFinanceWorkspace, useFinanceWorkspace } from './composables/useFinanceWorkspace';
import AppHeader from './components/AppHeader.vue';
import MetricGrid from './components/MetricGrid.vue';
import TabBar from './components/TabBar.vue';
import AccountsView from './views/AccountsView.vue';
import DeductionsView from './views/DeductionsView.vue';
import ImportView from './views/ImportView.vue';
import IncomeView from './views/IncomeView.vue';
import OverviewView from './views/OverviewView.vue';
import SavingsView from './views/SavingsView.vue';
import TransactionsView from './views/TransactionsView.vue';

const workspace = useFinanceWorkspace();
provideFinanceWorkspace(workspace);

const { activeTab, status } = workspace;
</script>

<template>
    <AppHeader />
    <main class="shell">
        <MetricGrid />
        <TabBar :active-tab="activeTab" @select="activeTab = $event" />
        <p v-if="status" class="status global-status">{{ status }}</p>

        <OverviewView v-show="activeTab === 'overview'" />
        <ImportView v-show="activeTab === 'import'" />
        <IncomeView v-show="activeTab === 'income'" />
        <DeductionsView v-show="activeTab === 'deductions'" />
        <SavingsView v-show="activeTab === 'savings'" />
        <AccountsView v-show="activeTab === 'accounts'" />
        <TransactionsView v-show="activeTab === 'transactions'" />
    </main>
</template>
