<script setup>
import { ArcElement, Chart, DoughnutController, Tooltip } from 'chart.js';
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue';
import { useFinanceWorkspaceContext } from '../composables/useFinanceWorkspace';
import { chartColors } from '../utils/constants';

Chart.register(ArcElement, DoughnutController, Tooltip);

const {
    overview,
    activeOverviewRange,
    overviewRangeOptions,
    overviewRangeLabel,
    money,
    monthlyMax,
    rangedMonthlyCashFlow,
    rangedSpendingByCategory,
    barHeight,
    chartSeries,
    chartDots,
    chartDateLabels,
    chartValueLabels,
    categorySpendingTotal,
    percent
} = useFinanceWorkspaceContext();

const categoryChart = ref(null);
const categoryChartCanvas = ref(null);
const categoryTooltip = ref({
    visible: false,
    x: 0,
    y: 0,
    color: '',
    label: '',
    amount: 0,
    share: 0
});
let categoryRenderId = 0;

const topCategory = computed(() => rangedSpendingByCategory.value[0] ?? null);

const topCategoryShare = computed(() =>
    topCategory.value && categorySpendingTotal.value > 0
        ? Number(topCategory.value.amount) / categorySpendingTotal.value
        : 0);

const categoryChartKey = computed(() =>
    rangedSpendingByCategory.value
        .map(category => `${category.category}:${category.amount}`)
        .join('|'));

const categoryColors = computed(() =>
    rangedSpendingByCategory.value.map((_, index) => chartColors[index % chartColors.length]));

const buildCategoryChartData = () => ({
    labels: rangedSpendingByCategory.value.map(category => category.category),
    datasets: [
        {
            data: rangedSpendingByCategory.value.map(category => Number(category.amount)),
            backgroundColor: [...categoryColors.value],
            borderColor: '#fff',
            borderWidth: 3,
            hoverBorderColor: '#17212b',
            hoverBorderWidth: 3
        }
    ]
});

const buildCategoryChartOptions = () => ({
    responsive: false,
    animation: false,
    cutout: '68%',
    layout: {
        padding: 12
    },
    elements: {
        arc: {
            borderRadius: 8
        }
    },
    plugins: {
        legend: {
            display: false
        },
        tooltip: {
            enabled: false,
            external: ({ tooltip }) => {
                if (tooltip.opacity === 0 || !tooltip.dataPoints?.length) {
                    categoryTooltip.value = {
                        ...categoryTooltip.value,
                        visible: false
                    };
                    return;
                }

                const point = tooltip.dataPoints[0];
                const value = Number(point.raw ?? 0);
                const total = categorySpendingTotal.value || 1;

                categoryTooltip.value = {
                    visible: true,
                    x: tooltip.caretX,
                    y: tooltip.caretY,
                    color: categoryColors.value[point.dataIndex] ?? '#17212b',
                    label: point.label,
                    amount: value,
                    share: value / total
                };
            }
        }
    }
});

const destroyCategoryChart = () => {
    categoryChart.value?.destroy();
    categoryChart.value = null;
    categoryTooltip.value = {
        ...categoryTooltip.value,
        visible: false
    };
};

const renderCategoryChart = async () => {
    const renderId = ++categoryRenderId;
    await nextTick();

    if (renderId !== categoryRenderId) {
        return;
    }

    destroyCategoryChart();

    if (!categoryChartCanvas.value || !rangedSpendingByCategory.value.length) {
        return;
    }

    categoryChart.value = new Chart(categoryChartCanvas.value, {
        type: 'doughnut',
        data: buildCategoryChartData(),
        options: buildCategoryChartOptions()
    });
};

onMounted(renderCategoryChart);
onBeforeUnmount(() => {
    categoryRenderId++;
    destroyCategoryChart();
});
watch([categoryChartKey, activeOverviewRange], renderCategoryChart);
</script>

<template>
    <section class="overview-toolbar">
        <div>
            <h2>Overview</h2>
            <p>{{ overviewRangeLabel }} view across cash flow, net worth, and spending mix</p>
        </div>
        <div class="segmented-control" aria-label="Overview time range">
            <button
                v-for="range in overviewRangeOptions"
                :key="range.value"
                type="button"
                :class="{ active: activeOverviewRange === range.value }"
                @click="activeOverviewRange = range.value"
            >
                {{ range.label }}
            </button>
        </div>
    </section>

    <section class="chart-grid">
        <article class="panel chart-panel">
            <div class="panel-heading">
                <div>
                    <h2>Spending Growth</h2>
                    <p>Monthly income, spending, and cash flow for {{ overviewRangeLabel }}</p>
                </div>
            </div>
            <div v-if="rangedMonthlyCashFlow.length" class="bars">
                <div v-for="point in rangedMonthlyCashFlow" :key="point.month" class="bar-month">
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
                    <p>Total plus account trajectories for {{ overviewRangeLabel }}</p>
                </div>
            </div>
            <svg v-if="chartSeries.length" class="line-chart" viewBox="0 0 640 286" role="img" aria-label="Net worth and account trajectory chart">
                <polyline class="chart-gridline" points="58,32 616,32"></polyline>
                <polyline class="chart-gridline" points="58,128 616,128"></polyline>
                <polyline class="chart-gridline" points="58,224 616,224"></polyline>
                <text v-for="label in chartValueLabels" :key="label.key" class="axis-label y-axis-label" x="50" :y="label.y + 4">{{ label.label }}</text>
                <line class="axis-line" x1="58" y1="224" x2="616" y2="224"></line>
                <text v-for="label in chartDateLabels" :key="label.key" class="axis-label x-axis-label" :x="label.x" y="256">{{ label.label }}</text>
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
                    <p>{{ overviewRangeLabel }} by category</p>
                </div>
            </div>
            <div v-if="rangedSpendingByCategory.length" class="category-breakdown">
                <div class="pie-summary">
                    <div class="doughnut-wrap">
                        <canvas ref="categoryChartCanvas" width="240" height="240" :aria-label="`Spending by category, ${money(categorySpendingTotal)} total`"></canvas>
                        <div class="category-chart-center">
                            <span>Total</span>
                            <strong>{{ money(categorySpendingTotal) }}</strong>
                        </div>
                        <div
                            v-show="categoryTooltip.visible"
                            class="category-tooltip"
                            :style="{ left: `${categoryTooltip.x}px`, top: `${categoryTooltip.y}px` }"
                        >
                            <span>
                                <i :style="{ background: categoryTooltip.color }"></i>
                                {{ categoryTooltip.label }}
                            </span>
                            <strong>{{ money(categoryTooltip.amount) }}</strong>
                            <small>{{ percent(categoryTooltip.share) }}</small>
                        </div>
                    </div>
                    <div class="pie-total">
                        <span>Top category</span>
                        <strong>{{ topCategory?.category }}</strong>
                        <small>{{ topCategory ? `${money(topCategory.amount)} (${percent(topCategoryShare)})` : 'No spending yet' }}</small>
                        <small>Taxes excluded</small>
                    </div>
                </div>
            </div>
            <p v-else class="empty">No spending in this range yet.</p>
        </article>
    </section>
</template>
