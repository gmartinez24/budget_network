<script setup>
import { useFinanceWorkspaceContext } from '../composables/useFinanceWorkspace';

const {
    income,
    incomeRecords,
    saveIncome,
    deleteIncome,
    dateLabel,
    money
} = useFinanceWorkspaceContext();
</script>

<template>
    <section class="tab-panel single-panel">
        <div class="panel income-panel">
            <div class="panel-heading">
                <div>
                    <h2>Income</h2>
                    <p>Gross money received</p>
                </div>
            </div>
            <form class="income-form" @submit.prevent="saveIncome">
                <label>
                    Date
                    <input v-model="income.date" type="date">
                </label>
                <label>
                    Source
                    <input v-model="income.source" type="text" placeholder="Paycheck, bonus, contract">
                </label>
                <label>
                    Gross income
                    <input v-model.number="income.grossIncome" type="number" min="0" step="0.01">
                </label>
                <button class="primary-button" type="submit">Add Income</button>
            </form>
            <div v-if="incomeRecords.length" class="mini-list">
                <div v-for="record in incomeRecords.slice(0, 4)" :key="record.id" class="mini-row">
                    <span>{{ dateLabel(record.date) }}</span>
                    <strong>{{ money(record.grossIncome) }}</strong>
                    <button class="text-button" type="button" @click="deleteIncome(record)">Delete</button>
                </div>
            </div>
        </div>
    </section>
</template>
