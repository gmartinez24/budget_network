<script setup>
import { computed, ref } from 'vue';
import { useFinanceWorkspaceContext } from '../composables/useFinanceWorkspace';

const {
    overview,
    money,
    percent,
    savingsRateText,
    savingsRateClass,
    netWorthGrowth,
    growthClass
} = useFinanceWorkspaceContext();

const spendingCardMode = ref('spending');
const spendingCardValue = computed(() => spendingCardMode.value === 'taxes'
    ? overview.value.yearTaxesPaid
    : overview.value.yearSpendingExcludingTaxes);
const spendingCardLabel = computed(() => spendingCardMode.value === 'taxes' ? 'Taxes paid this year' : 'Spending this year');
const spendingCardNote = computed(() => spendingCardMode.value === 'taxes'
    ? 'Federal, FICA, and categorized tax payments'
    : `${money(overview.value.yearTaxesPaid)} in taxes excluded`);
</script>

<template>
    <section class="metric-ticker" aria-label="Financial overview metrics">
        <div class="metric-track">
            <div
                v-for="copyIndex in 2"
                :key="copyIndex"
                class="metric-group"
                :aria-hidden="copyIndex === 2"
            >
                <article class="metric spending-metric" :class="{ 'tax-mode': spendingCardMode === 'taxes' }">
                    <div class="metric-icon spending-icon"><svg viewBox="0 0 24 24"><path d="M7 7V5a5 5 0 0 1 10 0v2M4 7h16l-1 14H5L4 7Z"/></svg></div>
                    <div class="metric-copy">
                        <span>{{ spendingCardLabel }}</span>
                        <strong>{{ money(spendingCardValue) }}</strong>
                        <small>{{ spendingCardNote }}</small>
                        <div class="metric-toggle" aria-label="Spending card display">
                            <button type="button" :tabindex="copyIndex === 2 ? -1 : 0" :class="{ active: spendingCardMode === 'spending' }" @click="spendingCardMode = 'spending'">Spend</button>
                            <button type="button" :tabindex="copyIndex === 2 ? -1 : 0" :class="{ active: spendingCardMode === 'taxes' }" @click="spendingCardMode = 'taxes'">Tax</button>
                        </div>
                    </div>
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
                    <div class="metric-icon cash-icon"><svg viewBox="0 0 24 24"><rect x="3" y="6" width="18" height="12" rx="2"/><circle cx="12" cy="12" r="2.5"/><path d="M7 9.5h.01M17 14.5h.01"/></svg></div>
                    <div class="metric-copy"><span>Cash Available</span><strong>{{ money(overview.cashAvailable) }}</strong><small>Across all cash accounts</small></div>
                </article>
                <article class="metric">
                    <div class="metric-icon networth-icon"><svg viewBox="0 0 24 24"><path d="m4 17 5-5 4 3 7-9"/><path d="M15 6h5v5"/></svg></div>
                    <div class="metric-copy"><span>Current net worth</span><strong>{{ money(overview.currentNetWorth) }}</strong><small :class="growthClass">{{ netWorthGrowth }}</small></div>
                </article>
            </div>
        </div>
    </section>
</template>
