<script setup>
import { useFinanceWorkspaceContext } from '../composables/useFinanceWorkspace';

const {
    overview,
    money,
    monthlyMax,
    barHeight,
    chartSeries,
    chartDots,
    categoryWidth
} = useFinanceWorkspaceContext();
</script>

<template>
    <section class="chart-grid">
        <article class="panel chart-panel">
            <div class="panel-heading">
                <div>
                    <h2>Spending Growth</h2>
                    <p>Monthly income, spending, and cash flow</p>
                </div>
            </div>
            <div v-if="overview.monthlyCashFlow.length" class="bars">
                <div v-for="point in overview.monthlyCashFlow" :key="point.month" class="bar-month">
                    <div class="bar-stack" :title="`${point.month}: ${money(point.spending)} spent`">
                        <span class="bar income" :style="{ height: barHeight(point.income, monthlyMax) }"></span>
                        <span class="bar spending" :style="{ height: barHeight(point.spending, monthlyMax) }"></span>
                    </div>
                    <strong>{{ point.month.split(' ')[0] }}</strong>
                    <small :class="point.net >= 0 ? 'good' : 'bad'">{{ money(point.net) }}</small>
                </div>
            </div>
            <p v-else class="empty">No imported transactions yet.</p>
        </article>

        <article class="panel chart-panel">
            <div class="panel-heading">
                <div>
                    <h2>Net Worth</h2>
                    <p>Total plus account trajectories</p>
                </div>
            </div>
            <svg v-if="chartSeries.length" class="line-chart" viewBox="0 0 640 260" role="img" aria-label="Net worth and account trajectory chart">
                <polyline class="chart-gridline" points="24,36 616,36"></polyline>
                <polyline class="chart-gridline" points="24,130 616,130"></polyline>
                <polyline class="chart-gridline" points="24,224 616,224"></polyline>
                <path v-for="series in chartSeries" :key="series.name" class="networth-line" :d="series.path" :style="{ stroke: series.color, strokeWidth: series.width }"></path>
                <circle v-for="dot in chartDots" :key="dot.key" :cx="dot.x" :cy="dot.y" r="4" :style="{ stroke: dot.color }"></circle>
            </svg>
            <div v-if="chartSeries.length" class="legend">
                <span v-for="series in chartSeries" :key="series.name">
                    <i :style="{ background: series.color }"></i>{{ series.name }}
                </span>
            </div>
            <p v-else class="empty">Add account balance snapshots to see growth.</p>
        </article>

        <article class="panel chart-panel category-panel">
            <div class="panel-heading">
                <div>
                    <h2>Spending</h2>
                    <p>Current month by category</p>
                </div>
            </div>
            <div v-if="overview.spendingByCategory.length" class="category-list">
                <div v-for="category in overview.spendingByCategory" :key="category.category" class="category-row">
                    <span>{{ category.category }}</span>
                    <div class="category-meter">
                        <i :style="{ width: categoryWidth(category.amount) }"></i>
                    </div>
                    <strong>{{ money(category.amount) }}</strong>
                </div>
            </div>
            <p v-else class="empty">No spending in the current month yet.</p>
        </article>
    </section>
</template>
