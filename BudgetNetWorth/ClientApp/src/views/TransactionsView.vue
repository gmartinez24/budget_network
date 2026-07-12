<script setup>
import CategorySelector from '../components/CategorySelector.vue';
import { useFinanceWorkspaceContext } from '../composables/useFinanceWorkspace';

const {
    query,
    manualTransaction,
    transactionKinds,
    knownCategories,
    transactions,
    filteredTransactions,
    saveManualTransaction,
    clearTransactions,
    dateLabel,
    amountClass,
    money,
    saveCategoryRuleForTransaction,
    deleteTransaction
} = useFinanceWorkspaceContext();
</script>

<template>
    <section class="panel manual-transaction-panel">
        <div class="panel-heading">
            <div>
                <h2>Manual Transaction</h2>
                <p>Add a transaction without importing a CSV</p>
            </div>
        </div>
        <form class="manual-transaction-form" @submit.prevent="saveManualTransaction">
            <label>
                Date
                <input v-model="manualTransaction.date" type="date" required>
            </label>
            <label class="manual-description">
                Description
                <input v-model="manualTransaction.description" type="text" required placeholder="Merchant or memo">
            </label>
            <label>
                Merchant
                <input v-model="manualTransaction.merchant" type="text" placeholder="Optional">
            </label>
            <label>
                Category
                <input v-model="manualTransaction.category" list="manual-category-options" type="text" required>
                <datalist id="manual-category-options">
                    <option v-for="category in knownCategories" :key="category" :value="category"></option>
                </datalist>
            </label>
            <label>
                Kind
                <select v-model="manualTransaction.transactionKind">
                    <option v-for="kind in transactionKinds" :key="kind" :value="kind">{{ kind }}</option>
                </select>
            </label>
            <label>
                Account
                <input v-model="manualTransaction.accountName" type="text" placeholder="Optional">
            </label>
            <label>
                Institution
                <input v-model="manualTransaction.institution" type="text" placeholder="Optional">
            </label>
            <label>
                Amount
                <input v-model.number="manualTransaction.amount" type="number" step="0.01" required>
            </label>
            <button class="primary-button" type="submit">Add Transaction</button>
        </form>
    </section>

    <section class="panel ledger-panel">
        <div class="panel-heading">
            <div>
                <h2>Transactions</h2>
                <p>Imported and manually entered activity</p>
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
