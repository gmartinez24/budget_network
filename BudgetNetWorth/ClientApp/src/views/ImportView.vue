<script setup>
import CategorySelector from '../components/CategorySelector.vue';
import { useFinanceWorkspaceContext } from '../composables/useFinanceWorkspace';

const {
    upload,
    uploading,
    savingImport,
    importPreview,
    invalidImportPreviewRows,
    importPreviewDebits,
    importPreviewCredits,
    importPreviewByCategory,
    transactionKinds,
    categoryRules,
    selectFile,
    uploadCsv,
    discardImportPreview,
    saveImportPreview,
    removePreviewTransaction,
    matchTargetLabel,
    deleteCategoryRule,
    money
} = useFinanceWorkspaceContext();
</script>

<template>
    <section class="tab-panel single-panel">
        <div class="panel import-panel">
            <div class="panel-heading">
                <div>
                    <h2>CSV Import</h2>
                    <p>Credit card and bank statement transactions</p>
                </div>
            </div>
            <form class="import-form" @submit.prevent="uploadCsv">
                <label>
                    Institution
                    <input v-model="upload.institution" type="text" placeholder="Chase, Amex, Capital One">
                </label>
                <label>
                    Account
                    <input v-model="upload.accountName" type="text" placeholder="Everyday card">
                </label>
                <label class="file-picker">
                    <span>{{ upload.file ? upload.file.name : 'Choose CSV file' }}</span>
                    <input type="file" accept=".csv,text/csv" @change="selectFile">
                </label>
                <label class="check-row">
                    <input v-model="upload.treatPositiveAmountsAsExpenses" type="checkbox">
                    <span>Positive purchase amounts are card charges</span>
                </label>
                <button class="primary-button" type="submit" :disabled="uploading || !upload.file">
                    {{ uploading ? 'Parsing...' : 'Preview CSV' }}
                </button>
            </form>
            <section v-if="importPreview.length" class="import-preview">
                <div class="preview-heading">
                    <div>
                        <h3>Import Preview</h3>
                        <p>{{ importPreview.length }} transactions ready to save</p>
                    </div>
                    <div class="preview-actions">
                        <button class="secondary-button" type="button" :disabled="savingImport" @click="discardImportPreview">Discard</button>
                        <button class="primary-button" type="button" :disabled="savingImport || invalidImportPreviewRows.length" @click="saveImportPreview">
                            {{ savingImport ? 'Saving...' : 'Save Import' }}
                        </button>
                    </div>
                </div>
                <div class="preview-summary">
                    <article>
                        <span>Debits</span>
                        <strong>{{ money(importPreviewDebits) }}</strong>
                    </article>
                    <article>
                        <span>Credits</span>
                        <strong>{{ money(importPreviewCredits) }}</strong>
                    </article>
                    <article>
                        <span>Needs review</span>
                        <strong>{{ invalidImportPreviewRows.length }}</strong>
                    </article>
                </div>
                <div v-if="importPreviewByCategory.length" class="preview-categories">
                    <span v-for="item in importPreviewByCategory" :key="item.category">
                        {{ item.category }} {{ money(item.amount) }}
                    </span>
                </div>
                <div class="table-wrap">
                    <table class="preview-table">
                        <thead>
                            <tr>
                                <th>Date</th>
                                <th>Description</th>
                                <th>Merchant</th>
                                <th>Category</th>
                                <th>Kind</th>
                                <th class="amount-cell">Amount</th>
                                <th class="action-cell">Action</th>
                            </tr>
                        </thead>
                        <tbody>
                            <tr v-for="transaction in importPreview" :key="transaction.id">
                                <td>
                                    <input v-model="transaction.date" class="preview-date" type="date">
                                </td>
                                <td>
                                    <input v-model="transaction.description" class="preview-description" type="text">
                                </td>
                                <td>
                                    <input v-model="transaction.merchant" class="preview-merchant" type="text">
                                </td>
                                <td>
                                    <CategorySelector :transaction="transaction" preview />
                                </td>
                                <td>
                                    <select v-model="transaction.transactionKind" class="preview-kind">
                                        <option v-for="kind in transactionKinds" :key="kind">{{ kind }}</option>
                                    </select>
                                </td>
                                <td class="amount-cell">
                                    <input v-model.number="transaction.amount" class="preview-amount" type="number" step="0.01">
                                </td>
                                <td class="action-cell">
                                    <button class="text-button" type="button" @click="removePreviewTransaction(transaction)">Remove</button>
                                </td>
                            </tr>
                        </tbody>
                    </table>
                </div>
            </section>
            <div v-if="categoryRules.length" class="rule-list">
                <div v-for="rule in categoryRules" :key="rule.id" class="rule-row">
                    <span>{{ matchTargetLabel(rule.matchTarget) }}</span>
                    <strong>{{ rule.matchText }}</strong>
                    <span>{{ rule.category }}</span>
                    <button class="text-button" type="button" @click="deleteCategoryRule(rule)">Delete</button>
                </div>
            </div>
        </div>
    </section>
</template>
