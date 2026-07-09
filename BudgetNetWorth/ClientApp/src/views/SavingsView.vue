<script setup>
import { useFinanceWorkspaceContext } from '../composables/useFinanceWorkspace';

const {
    savingsInvestment,
    savingsInvestmentRecords,
    saveSavingsInvestment,
    deleteSavingsInvestment,
    dateLabel,
    money
} = useFinanceWorkspaceContext();
</script>

<template>
    <section class="tab-panel single-panel">
        <div class="panel savings-panel">
            <div class="panel-heading">
                <div>
                    <h2>Saving / Investing</h2>
                    <p>Contributions into savings and investment accounts</p>
                </div>
            </div>
            <form class="savings-form" @submit.prevent="saveSavingsInvestment">
                <label>
                    Date
                    <input v-model="savingsInvestment.date" type="date">
                </label>
                <label>
                    Account
                    <input v-model="savingsInvestment.accountName" type="text" placeholder="401k, Roth IRA, HYSA">
                </label>
                <label>
                    Category
                    <select v-model="savingsInvestment.category">
                        <option>Savings</option>
                        <option>Investment</option>
                        <option>Retirement</option>
                        <option>Emergency fund</option>
                        <option>HSA</option>
                    </select>
                </label>
                <label>
                    Description
                    <input v-model="savingsInvestment.description" type="text" placeholder="Paycheck contribution, transfer, deposit">
                </label>
                <label>
                    Amount
                    <input v-model.number="savingsInvestment.amount" type="number" min="0" step="0.01">
                </label>
                <button class="primary-button" type="submit">Add Entry</button>
            </form>
            <div v-if="savingsInvestmentRecords.length" class="mini-list">
                <div v-for="record in savingsInvestmentRecords.slice(0, 8)" :key="record.id" class="mini-row savings-row">
                    <span>{{ dateLabel(record.date) }}</span>
                    <span>{{ record.accountName }}</span>
                    <span>{{ record.category }}</span>
                    <strong>{{ money(record.amount) }}</strong>
                    <button class="text-button" type="button" @click="deleteSavingsInvestment(record)">Delete</button>
                </div>
            </div>
        </div>
    </section>
</template>
