<script setup>
import { useFinanceWorkspaceContext } from '../composables/useFinanceWorkspace';

const {
    payrollDeduction,
    payrollDeductionRecords,
    expenseCategories,
    savePayrollDeduction,
    deletePayrollDeduction,
    dateLabel,
    money
} = useFinanceWorkspaceContext();
</script>

<template>
    <section class="tab-panel single-panel">
        <div class="panel deductions-panel">
            <div class="panel-heading">
                <div>
                    <h2>Payroll Deductions</h2>
                    <p>Taxes and benefits that should count as spending</p>
                </div>
            </div>
            <form class="deduction-form" @submit.prevent="savePayrollDeduction">
                <label>
                    Date
                    <input v-model="payrollDeduction.date" type="date">
                </label>
                <label>
                    Description
                    <input v-model="payrollDeduction.description" type="text" placeholder="Federal tax, FICA tax, health insurance">
                </label>
                <label>
                    Category
                    <select v-model="payrollDeduction.category">
                        <option v-for="category in expenseCategories" :key="category">{{ category }}</option>
                    </select>
                </label>
                <label>
                    Source
                    <input v-model="payrollDeduction.source" type="text" placeholder="Payroll">
                </label>
                <label>
                    Amount
                    <input v-model.number="payrollDeduction.amount" type="number" min="0" step="0.01">
                </label>
                <button class="primary-button" type="submit">Add Deduction</button>
            </form>
            <div v-if="payrollDeductionRecords.length" class="mini-list">
                <div v-for="record in payrollDeductionRecords.slice(0, 10)" :key="record.id" class="mini-row deduction-row">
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
