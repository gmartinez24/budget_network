<script setup>
import { useFinanceWorkspaceContext } from '../composables/useFinanceWorkspace';

const {
    overview,
    transactions,
    money,
    percent,
    spendingTrend,
    spendingTrendClass,
    savingsRateText,
    savingsRateClass,
    netWorthGrowth,
    growthClass
} = useFinanceWorkspaceContext();
</script>

<template>
    <section class="metric-grid">
        <article class="metric">
            <div class="metric-icon spending-icon"><svg viewBox="0 0 24 24"><path d="M7 7V5a5 5 0 0 1 10 0v2M4 7h16l-1 14H5L4 7Z"/></svg></div>
            <div class="metric-copy"><span>Spending this year</span><strong>{{ money(overview.yearSpending) }}</strong><small :class="spendingTrendClass">{{ spendingTrend }}</small></div>
        </article>
        <article class="metric">
            <div class="metric-icon income-icon"><svg viewBox="0 0 24 24"><rect x="4" y="5" width="16" height="14" rx="2"/><path d="M8 9h8m-8 4h5"/></svg></div>
            <div class="metric-copy"><span>Gross income this year</span><strong>{{ money(overview.yearGrossIncome) }}</strong><small>Recorded income year to date</small></div>
        </article>
        <article class="metric">
            <div class="metric-icon savings-icon"><svg viewBox="0 0 24 24"><path d="M5 10h14v10H5zM8 10V7a4 4 0 0 1 8 0v3M12 14v2"/></svg></div>
            <div class="metric-copy"><span>Gross savings rate</span><strong>{{ percent(overview.grossSavingsRate) }}</strong><small :class="savingsRateClass">{{ savingsRateText }}</small></div>
        </article>
        <article class="metric">
            <div class="metric-icon networth-icon"><svg viewBox="0 0 24 24"><path d="m4 17 5-5 4 3 7-9"/><path d="M15 6h5v5"/></svg></div>
            <div class="metric-copy"><span>Current net worth</span><strong>{{ money(overview.currentNetWorth) }}</strong><small :class="growthClass">{{ netWorthGrowth }}</small></div>
        </article>
        <article class="metric">
            <div class="metric-icon accounts-icon"><svg viewBox="0 0 24 24"><path d="M3 9h18M5 9v9m4-9v9m6-9v9m4-9v9M3 18h18M12 3l9 4H3l9-4Z"/></svg></div>
            <div class="metric-copy"><span>Tracked accounts</span><strong>{{ overview.accounts.length }}</strong><small>{{ transactions.length }} imported transactions</small></div>
        </article>
    </section>
</template>
