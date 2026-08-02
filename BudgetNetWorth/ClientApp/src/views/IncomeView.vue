<script setup>
import { computed } from 'vue';
import { useFinanceWorkspaceContext } from '../composables/useFinanceWorkspace';

const {
    income,
    incomeRecords,
    payrollDeductionRecords,
    savingsInvestmentRecords,
    saveIncome,
    deleteIncome,
    deletePayrollDeduction,
    dateLabel,
    money
} = useFinanceWorkspaceContext();

const deductionFields = computed(() => [
    { key: 'healthInsurance', label: 'Health insurance' },
    { key: 'dentalInsurance', label: 'Dental insurance' },
    { key: 'visionInsurance', label: 'Vision insurance' },
    { key: 'federalTax', label: 'Federal tax' },
    { key: 'ficaTax', label: 'FICA tax' }
]);

const totalDeductions = computed(() => deductionFields.value
    .reduce((total, field) => total + Number(income[field.key] || 0), 0));
const retirementSavings = computed(() => Number(income.retirement401k || 0));
const estimatedDeposit = computed(() => Number(income.grossIncome || 0) - totalDeductions.value - retirementSavings.value);

const recentPayrollEntries = computed(() => incomeRecords.value.slice(0, 8).map(record => ({
    ...record,
    deductions: payrollDeductionRecords.value.filter(deduction => deduction.incomeRecordId === record.id),
    retirementSavings: savingsInvestmentRecords.value.find(saving => saving.incomeRecordId === record.id) ?? null
})));
</script>

<template>
    <section class="income-workspace">
        <div class="panel income-panel payroll-entry-panel">
            <div class="panel-heading">
                <div>
                    <h2>Income & Payroll Entry</h2>
                    <p>Record gross income, paycheck deductions, and retirement savings together</p>
                </div>
            </div>
            <form class="income-form" @submit.prevent="saveIncome">
                <div class="income-primary-fields">
                    <label>
                        Date
                        <input v-model="income.date" type="date" required>
                    </label>
                    <label>
                        Income description
                        <input v-model="income.source" type="text" required placeholder="Paycheck, bonus, contract">
                    </label>
                    <label>
                        Gross income
                        <input v-model.number="income.grossIncome" type="number" min="0.01" step="0.01" required>
                    </label>
                </div>

                <section class="payroll-form-section deduction-section">
                    <div class="payroll-section-heading">
                        <div><h3>Paycheck deductions</h3><p>These amounts are recorded as spending and do not reduce gross income.</p></div>
                        <strong>{{ money(totalDeductions) }}</strong>
                    </div>
                    <div class="payroll-field-grid">
                        <label v-for="field in deductionFields" :key="field.key">
                            {{ field.label }}
                            <input v-model.number="income[field.key]" type="number" min="0" step="0.01">
                        </label>
                    </div>
                </section>

                <section class="payroll-form-section savings-section">
                    <div class="payroll-section-heading">
                        <div><h3>Retirement saving</h3><p>Recorded as 401k retirement savings—not as a deduction or spending.</p></div>
                        <strong class="good">{{ money(retirementSavings) }}</strong>
                    </div>
                    <label class="retirement-field">
                        401k contribution
                        <input v-model.number="income.retirement401k" type="number" min="0" step="0.01">
                    </label>
                </section>

                <div class="payroll-submit-row">
                    <div class="payroll-calculation">
                        <span><small>Gross income</small><strong>{{ money(income.grossIncome) }}</strong></span>
                        <i>−</i>
                        <span><small>Deductions</small><strong>{{ money(totalDeductions) }}</strong></span>
                        <i>−</i>
                        <span><small>401k saving</small><strong>{{ money(retirementSavings) }}</strong></span>
                        <i>=</i>
                        <span class="estimated-deposit"><small>Estimated deposit</small><strong>{{ money(estimatedDeposit) }}</strong></span>
                    </div>
                    <button class="primary-button" type="submit">Save Payroll Entry</button>
                </div>
            </form>
        </div>

        <div class="panel payroll-history-panel">
            <div class="panel-heading">
                <div><h2>Income History</h2><p>Recent gross income with linked deductions and savings</p></div>
            </div>
            <div v-if="recentPayrollEntries.length" class="payroll-history-list">
                <article v-for="record in recentPayrollEntries" :key="record.id" class="payroll-history-card">
                    <div class="payroll-history-main">
                        <span class="payroll-date">{{ dateLabel(record.date) }}</span>
                        <span class="payroll-source"><strong>{{ record.source }}</strong><small>Gross income</small></span>
                        <strong class="payroll-gross good">{{ money(record.grossIncome) }}</strong>
                        <button class="text-button" type="button" @click="deleteIncome(record)">Delete</button>
                    </div>
                    <div v-if="record.deductions.length || record.retirementSavings" class="payroll-history-details">
                        <span v-for="deduction in record.deductions" :key="deduction.id">
                            <small>{{ deduction.description }}</small><strong class="bad">{{ money(deduction.amount) }}</strong>
                        </span>
                        <span v-if="record.retirementSavings" class="payroll-saving-detail">
                            <small>401k saving</small><strong class="good">{{ money(record.retirementSavings.amount) }}</strong>
                        </span>
                    </div>
                </article>
            </div>
            <p v-else class="empty">Add your first income or paycheck entry.</p>
        </div>

        <div v-if="payrollDeductionRecords.length" class="panel deduction-history-panel">
            <div class="panel-heading">
                <div><h2>Deduction History</h2><p>All existing tax and insurance deduction records</p></div>
            </div>
            <div class="mini-list">
                <div v-for="record in payrollDeductionRecords.slice(0, 12)" :key="record.id" class="mini-row deduction-history-row">
                    <span>{{ dateLabel(record.date) }}</span>
                    <span>{{ record.description }}</span>
                    <span>{{ record.category }}</span>
                    <strong>{{ money(record.amount) }}</strong>
                    <button class="text-button" type="button" @click="deletePayrollDeduction(record)">Delete</button>
                </div>
            </div>
        </div>
    </section>
</template>
