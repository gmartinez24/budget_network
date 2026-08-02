<script setup>
import { provideFinanceWorkspace, useFinanceWorkspace } from './composables/useFinanceWorkspace';
import AppHeader from './components/AppHeader.vue';
import MetricGrid from './components/MetricGrid.vue';
import TabBar from './components/TabBar.vue';
import AccountsView from './views/AccountsView.vue';
import CashFlowView from './views/CashFlowView.vue';
import ImportView from './views/ImportView.vue';
import IncomeView from './views/IncomeView.vue';
import GoalsView from './views/GoalsView.vue';
import OverviewView from './views/OverviewView.vue';
import SavingsView from './views/SavingsView.vue';
import TransactionsView from './views/TransactionsView.vue';

const workspace = useFinanceWorkspace();
provideFinanceWorkspace(workspace);

const { activeTab, status } = workspace;
</script>

<template>
    <div class="app-frame">
        <TabBar :active-tab="activeTab" @select="activeTab = $event" />
        <div class="app-workspace">
            <AppHeader :active-tab="activeTab" />
            <main class="shell">
                <MetricGrid v-if="activeTab === 'overview'" />
                <p v-if="status" class="status global-status">{{ status }}</p>

                <section v-show="activeTab === 'overview'"><OverviewView /></section>
                <section v-show="activeTab === 'import'"><ImportView /></section>
                <section v-show="activeTab === 'income'"><IncomeView /></section>
                <section v-show="activeTab === 'savings'"><SavingsView /></section>
                <section v-show="activeTab === 'goals'"><GoalsView /></section>
                <section v-show="activeTab === 'accounts'"><AccountsView /></section>
                <section v-show="activeTab === 'transactions'"><TransactionsView /></section>
                <section v-show="activeTab === 'cashflow'"><CashFlowView /></section>
            </main>
        </div>
    </div>
</template>
