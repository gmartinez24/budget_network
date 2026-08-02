<script setup>
import { computed, ref } from 'vue';
import { useFinanceWorkspaceContext } from '../composables/useFinanceWorkspace';

const { incomeRecords, transactions, money } = useFinanceWorkspaceContext();

const toIso = date => date.toISOString().slice(0, 10);
const parseIso = value => new Date(`${value}T12:00:00`);
const today = new Date();
const monthStart = new Date(today.getFullYear(), today.getMonth(), 1, 12);
const monthEnd = new Date(today.getFullYear(), today.getMonth() + 1, 0, 12);

const startDate = ref(toIso(monthStart));
const endDate = ref(toIso(monthEnd));

const allEvents = computed(() => [
    ...incomeRecords.value.map(record => ({
        id: `income-${record.id}`,
        date: record.date,
        title: record.source || 'Income',
        detail: 'Income record',
        category: 'Income',
        kind: 'income',
        amount: Number(record.grossIncome || 0)
    })),
    ...transactions.value.map(transaction => {
        const amount = Number(transaction.amount || 0);
        const isTransfer = transaction.isCashFlowNeutral
            || transaction.transactionKind === 'Transfer'
            || transaction.transactionKind === 'Card payment';

        return {
            id: `transaction-${transaction.id}`,
            date: transaction.date,
            title: transaction.description || transaction.merchant || 'Transaction',
            detail: [transaction.accountName, transaction.institution].filter(Boolean).join(' · ') || 'Transaction',
            category: transaction.transactionKind || transaction.category || 'Transaction',
            kind: isTransfer ? 'transfer' : amount >= 0 ? 'inflow' : 'expense',
            amount
        };
    })
].sort((left, right) => left.date.localeCompare(right.date)
    || right.amount - left.amount
    || left.title.localeCompare(right.title)));

const visibleEvents = computed(() => {
    if (!startDate.value || !endDate.value || startDate.value > endDate.value) {
        return [];
    }

    return allEvents.value.filter(event => event.date >= startDate.value && event.date <= endDate.value);
});

const groupedEvents = computed(() => {
    const groups = [];
    for (const event of visibleEvents.value) {
        let group = groups[groups.length - 1];
        if (!group || group.date !== event.date) {
            const date = parseIso(event.date);
            group = {
                date: event.date,
                weekday: date.toLocaleDateString('en-US', { weekday: 'short' }),
                day: date.toLocaleDateString('en-US', { day: 'numeric' }),
                month: date.toLocaleDateString('en-US', { month: 'short' }),
                events: [],
                total: 0
            };
            groups.push(group);
        }

        group.events.push(event);
        group.total += event.amount;
    }

    return groups;
});

const recordedIncome = computed(() => visibleEvents.value
    .filter(event => event.kind === 'income')
    .reduce((total, event) => total + event.amount, 0));
const transactionInflows = computed(() => visibleEvents.value
    .filter(event => event.id.startsWith('transaction-') && event.amount > 0)
    .reduce((total, event) => total + event.amount, 0));
const transactionOutflows = computed(() => visibleEvents.value
    .filter(event => event.id.startsWith('transaction-') && event.amount < 0)
    .reduce((total, event) => total + Math.abs(event.amount), 0));
const netActivity = computed(() => visibleEvents.value.reduce((total, event) => total + event.amount, 0));
const rangeIsInvalid = computed(() => Boolean(startDate.value && endDate.value && startDate.value > endDate.value));
const rangeDays = computed(() => {
    if (rangeIsInvalid.value || !startDate.value || !endDate.value) {
        return 0;
    }

    return Math.round((parseIso(endDate.value) - parseIso(startDate.value)) / 86400000) + 1;
});
const rangeLabel = computed(() => {
    if (rangeIsInvalid.value) {
        return 'Choose an end date after the start date';
    }

    const options = { month: 'short', day: 'numeric', year: 'numeric' };
    return `${parseIso(startDate.value).toLocaleDateString('en-US', options)} – ${parseIso(endDate.value).toLocaleDateString('en-US', options)}`;
});

const setRange = preset => {
    const now = new Date();
    let start = new Date(now.getFullYear(), now.getMonth(), 1, 12);
    let end = new Date(now.getFullYear(), now.getMonth() + 1, 0, 12);

    if (preset === '30d' || preset === '90d') {
        const days = preset === '30d' ? 29 : 89;
        start = new Date(now.getFullYear(), now.getMonth(), now.getDate() - days, 12);
        end = new Date(now.getFullYear(), now.getMonth(), now.getDate(), 12);
    } else if (preset === 'ytd') {
        start = new Date(now.getFullYear(), 0, 1, 12);
        end = new Date(now.getFullYear(), now.getMonth(), now.getDate(), 12);
    } else if (preset === 'all' && allEvents.value.length) {
        startDate.value = allEvents.value[0].date;
        endDate.value = allEvents.value[allEvents.value.length - 1].date;
        return;
    }

    startDate.value = toIso(start);
    endDate.value = toIso(end);
};

const shiftRange = direction => {
    if (!rangeDays.value) {
        return;
    }

    const start = parseIso(startDate.value);
    const end = parseIso(endDate.value);
    start.setDate(start.getDate() + direction * rangeDays.value);
    end.setDate(end.getDate() + direction * rangeDays.value);
    startDate.value = toIso(start);
    endDate.value = toIso(end);
};
</script>

<template>
    <section class="cashflow-page">
        <div class="cashflow-toolbar panel">
            <div>
                <h2>Cash Flow Calendar</h2>
                <p>{{ rangeLabel }} <span v-if="rangeDays">· {{ rangeDays }} days</span></p>
            </div>
            <div class="cashflow-date-controls">
                <button class="date-step-button" type="button" aria-label="Previous date range" @click="shiftRange(-1)">‹</button>
                <label>From<input v-model="startDate" type="date"></label>
                <label>To<input v-model="endDate" type="date"></label>
                <button class="date-step-button" type="button" aria-label="Next date range" @click="shiftRange(1)">›</button>
            </div>
            <div class="cashflow-presets" aria-label="Quick date ranges">
                <button type="button" @click="setRange('month')">This month</button>
                <button type="button" @click="setRange('30d')">30 days</button>
                <button type="button" @click="setRange('90d')">90 days</button>
                <button type="button" @click="setRange('ytd')">YTD</button>
                <button type="button" @click="setRange('all')">All activity</button>
            </div>
        </div>

        <div class="cashflow-layout">
            <article class="panel cashflow-agenda">
                <div class="panel-heading cashflow-list-heading">
                    <div>
                        <h2>Activity</h2>
                        <p>Income records and transactions in chronological order</p>
                    </div>
                    <span class="entry-count">{{ visibleEvents.length }} {{ visibleEvents.length === 1 ? 'entry' : 'entries' }}</span>
                </div>

                <p v-if="rangeIsInvalid" class="empty cashflow-empty">The end date must be on or after the start date.</p>
                <div v-else-if="groupedEvents.length" class="cashflow-days">
                    <section v-for="group in groupedEvents" :key="group.date" class="cashflow-day">
                        <div class="cashflow-date">
                            <span>{{ group.weekday }}</span>
                            <strong>{{ group.day }}</strong>
                            <small>{{ group.month }}</small>
                        </div>
                        <div class="cashflow-day-line" aria-hidden="true"><i></i></div>
                        <div class="cashflow-day-events">
                            <article v-for="event in group.events" :key="event.id" class="cashflow-entry" :class="`cashflow-${event.kind}`">
                                <span class="cashflow-entry-icon" aria-hidden="true">
                                    <svg v-if="event.kind === 'income' || event.kind === 'inflow'" viewBox="0 0 24 24"><path d="M12 4v16m-5-5 5 5 5-5"/></svg>
                                    <svg v-else-if="event.kind === 'expense'" viewBox="0 0 24 24"><path d="M12 20V4m-5 5 5-5 5 5"/></svg>
                                    <svg v-else viewBox="0 0 24 24"><path d="M7 7h12m0 0-3-3m3 3-3 3M17 17H5m0 0 3-3m-3 3 3 3"/></svg>
                                </span>
                                <span class="cashflow-entry-copy">
                                    <strong>{{ event.title }}</strong>
                                    <small>{{ event.category }} · {{ event.detail }}</small>
                                </span>
                                <strong class="cashflow-amount" :class="event.amount >= 0 ? 'good' : 'bad'">
                                    {{ event.amount > 0 ? '+' : '' }}{{ money(event.amount) }}
                                </strong>
                            </article>
                            <div v-if="group.events.length > 1" class="cashflow-day-total">
                                <span>Daily net</span>
                                <strong :class="group.total >= 0 ? 'good' : 'bad'">{{ group.total > 0 ? '+' : '' }}{{ money(group.total) }}</strong>
                            </div>
                        </div>
                    </section>
                </div>
                <p v-else class="empty cashflow-empty">No income or transactions fall within this date range.</p>
            </article>

            <aside class="cashflow-sidebar">
                <article class="panel cashflow-summary">
                    <div class="panel-heading"><div><h2>Range Summary</h2><p>{{ rangeDays }} day view</p></div></div>
                    <dl>
                        <div><dt>Income records</dt><dd class="good">+{{ money(recordedIncome) }}</dd></div>
                        <div><dt>Transaction inflows</dt><dd class="good">+{{ money(transactionInflows) }}</dd></div>
                        <div><dt>Transaction outflows</dt><dd class="bad">-{{ money(transactionOutflows) }}</dd></div>
                        <div class="cashflow-net"><dt>Net activity</dt><dd :class="netActivity >= 0 ? 'good' : 'bad'">{{ netActivity > 0 ? '+' : '' }}{{ money(netActivity) }}</dd></div>
                    </dl>
                </article>
                <article class="panel cashflow-legend">
                    <div class="panel-heading"><div><h2>Included Activity</h2><p>Nothing is hidden from the selected range</p></div></div>
                    <ul>
                        <li><i class="legend-income"></i><span><strong>Income records</strong><small>Paychecks and other recorded income</small></span></li>
                        <li><i class="legend-inflow"></i><span><strong>Transaction inflows</strong><small>Refunds and positive transactions</small></span></li>
                        <li><i class="legend-expense"></i><span><strong>Expenses</strong><small>All negative transactions</small></span></li>
                        <li><i class="legend-transfer"></i><span><strong>Transfers & payments</strong><small>Shown and labeled instead of filtered out</small></span></li>
                    </ul>
                </article>
            </aside>
        </div>
    </section>
</template>
