<script setup>
import CategorySelector from '../components/CategorySelector.vue';
import { useFinanceWorkspaceContext } from '../composables/useFinanceWorkspace';

const {
    query,
    transactions,
    filteredTransactions,
    clearTransactions,
    dateLabel,
    amountClass,
    money,
    saveCategoryRuleForTransaction,
    deleteTransaction
} = useFinanceWorkspaceContext();
</script>

<template>
    <section class="panel ledger-panel">
        <div class="panel-heading">
            <div>
                <h2>Transactions</h2>
                <p>Automatically imported from CSV statements</p>
            </div>
            <div class="ledger-actions">
                <input v-model="query" class="search" type="search" placeholder="Search transactions">
                <button class="danger-button" type="button" :disabled="!transactions.length" @click="clearTransactions">
                    Clear Transactions
                </button>
            </div>
        </div>
        <div class="table-wrap">
            <table>
                <thead>
                    <tr>
                        <th>Date</th>
                        <th>Description</th>
                        <th>Category</th>
                        <th>Kind</th>
                        <th>Account</th>
                        <th class="amount-cell">Amount</th>
                        <th class="action-cell">Action</th>
                    </tr>
                </thead>
                <tbody>
                    <tr v-for="transaction in filteredTransactions" :key="transaction.id">
                        <td>{{ dateLabel(transaction.date) }}</td>
                        <td>{{ transaction.description }}</td>
                        <td>
                            <CategorySelector :transaction="transaction" />
                        </td>
                        <td><span class="pill">{{ transaction.transactionKind || 'Expense' }}</span></td>
                        <td>{{ transaction.accountName }}</td>
                        <td class="amount-cell" :class="amountClass(transaction)">
                            {{ money(transaction.amount) }}
                        </td>
                        <td class="action-cell">
                            <button class="text-button rule-button" type="button" @click="saveCategoryRuleForTransaction(transaction)">Save Rule</button>
                            <button class="text-button" type="button" @click="deleteTransaction(transaction)">Delete</button>
                        </td>
                    </tr>
                </tbody>
            </table>
        </div>
        <p v-if="!filteredTransactions.length" class="empty">No matching transactions.</p>
    </section>
</template>
