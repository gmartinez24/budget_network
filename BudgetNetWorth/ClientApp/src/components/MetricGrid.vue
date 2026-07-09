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
            <span>Spending this year</span>
            <strong>{{ money(overview.yearSpending) }}</strong>
            <small :class="spendingTrendClass">{{ spendingTrend }}</small>
        </article>
        <article class="metric">
            <span>Gross income this year</span>
            <strong>{{ money(overview.yearGrossIncome) }}</strong>
            <small>Recorded income year to date</small>
        </article>
        <article class="metric">
            <span>Gross income this month</span>
            <strong>{{ money(overview.monthIncome) }}</strong>
            <small>Current month gross income</small>
        </article>
        <article class="metric">
            <span>Gross savings rate</span>
            <strong>{{ percent(overview.grossSavingsRate) }}</strong>
            <small :class="savingsRateClass">{{ savingsRateText }}</small>
        </article>
        <article class="metric">
            <span>Current net worth</span>
            <strong>{{ money(overview.currentNetWorth) }}</strong>
            <small :class="growthClass">{{ netWorthGrowth }}</small>
        </article>
        <article class="metric">
            <span>Tracked accounts</span>
            <strong>{{ overview.accounts.length }}</strong>
            <small>{{ transactions.length }} imported transactions</small>
        </article>
    </section>
</template>
