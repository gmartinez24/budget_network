<script setup>
import { useFinanceWorkspaceContext } from '../composables/useFinanceWorkspace';

const {
    account,
    balance,
    overview,
    accountClassifications,
    accountEdit,
    saveAccount,
    saveAccountSnapshot,
    isEditingAccount,
    saveAccountEdit,
    cancelAccountEdit,
    editAccount,
    deleteAccount,
    dateLabel,
    money
} = useFinanceWorkspaceContext();
</script>

<template>
    <section>
        <div class="tab-panel single-panel">
            <div class="panel account-panel">
                <div class="panel-heading">
                    <div>
                        <h2>Accounts</h2>
                        <p>Create accounts and record balance snapshots</p>
                    </div>
                </div>
                <form class="account-form" @submit.prevent="saveAccount">
                    <label>
                        Account name
                        <input v-model="account.name" type="text" placeholder="401k, Mortgage, Checking">
                    </label>
                    <label>
                        Balance type
                        <select v-model="account.type">
                            <option>Asset</option>
                            <option>Liability</option>
                        </select>
                    </label>
                    <label>
                        Classification
                        <select v-model="account.classification">
                            <option v-for="classification in accountClassifications" :key="classification">{{ classification }}</option>
                        </select>
                    </label>
                    <label>
                        Institution
                        <input v-model="account.institution" type="text" placeholder="Fidelity, Chase, Zillow">
                    </label>
                    <label>
                        Starting balance
                        <input v-model.number="account.startingBalance" type="number" min="0" step="0.01">
                    </label>
                    <button class="secondary-button" type="submit">Create Account</button>
                </form>

                <form class="balance-form" @submit.prevent="saveAccountSnapshot">
                    <label>
                        Account
                        <select v-model="balance.accountId">
                            <option disabled value="">Choose account</option>
                            <option v-for="item in overview.accounts" :key="item.id" :value="item.id">
                                {{ item.name }}
                            </option>
                        </select>
                    </label>
                    <label>
                        Date
                        <input v-model="balance.date" type="date">
                    </label>
                    <label>
                        Balance
                        <input v-model.number="balance.balance" type="number" min="0" step="0.01">
                    </label>
                    <button class="secondary-button" type="submit" :disabled="!balance.accountId">Save Balance</button>
                </form>
            </div>
        </div>

        <section class="panel accounts-table-panel">
            <div class="panel-heading">
                <div>
                    <h2>Account Balances</h2>
                    <p>Latest balance and contribution to net worth</p>
                </div>
            </div>
            <div class="table-wrap">
                <table>
                    <thead>
                        <tr>
                            <th>Account</th>
                            <th>Classification</th>
                            <th>Balance type</th>
                            <th>Institution</th>
                            <th>Last updated</th>
                            <th class="amount-cell">Balance</th>
                            <th class="amount-cell">Net worth impact</th>
                            <th class="action-cell">Action</th>
                        </tr>
                    </thead>
                    <tbody>
                        <tr v-for="item in overview.accounts" :key="item.id">
                            <td>
                                <input v-if="isEditingAccount(item)" v-model="accountEdit.name" class="account-name-edit" type="text" aria-label="Account name">
                                <strong v-else>{{ item.name }}</strong>
                            </td>
                            <td>
                                <select v-if="isEditingAccount(item)" v-model="accountEdit.classification" class="account-classification-edit" aria-label="Account classification">
                                    <option v-for="classification in accountClassifications" :key="classification">{{ classification }}</option>
                                </select>
                                <span v-else class="pill classification-pill">{{ item.classification || 'Other' }}</span>
                            </td>
                            <td>
                                <select v-if="isEditingAccount(item)" v-model="accountEdit.type" class="account-type-edit" aria-label="Balance type">
                                    <option>Asset</option>
                                    <option>Liability</option>
                                </select>
                                <span v-else class="pill">{{ item.type }}</span>
                            </td>
                            <td>
                                <input v-if="isEditingAccount(item)" v-model="accountEdit.institution" class="account-institution-edit" type="text" aria-label="Institution">
                                <span v-else>{{ item.institution || 'Manual' }}</span>
                            </td>
                            <td>
                                <input
                                    v-if="isEditingAccount(item)"
                                    v-model="accountEdit.date"
                                    class="account-date-edit"
                                    type="date">
                                <span v-else>{{ item.lastUpdated ? dateLabel(item.lastUpdated) : 'No snapshots' }}</span>
                            </td>
                            <td class="amount-cell">
                                <input
                                    v-if="isEditingAccount(item)"
                                    v-model.number="accountEdit.balance"
                                    class="account-balance-edit"
                                    type="number"
                                    min="0"
                                    step="0.01"
                                    @keydown.enter.prevent="saveAccountEdit(item)"
                                    @keydown.escape.prevent="cancelAccountEdit">
                                <span v-else>{{ money(item.currentBalance) }}</span>
                            </td>
                            <td class="amount-cell" :class="item.signedBalance >= 0 ? 'good' : 'bad'">
                                {{ money(item.signedBalance) }}
                            </td>
                            <td class="action-cell">
                                <template v-if="isEditingAccount(item)">
                                    <button class="text-button rule-button" type="button" @click="saveAccountEdit(item)">Save</button>
                                    <button class="text-button" type="button" @click="cancelAccountEdit">Cancel</button>
                                </template>
                                <template v-else>
                                    <button class="text-button rule-button" type="button" @click="editAccount(item)">Edit</button>
                                    <button class="text-button" type="button" @click="deleteAccount(item)">Delete</button>
                                </template>
                            </td>
                        </tr>
                    </tbody>
                </table>
            </div>
            <p v-if="!overview.accounts.length" class="empty">Create your first asset or liability account.</p>
        </section>
    </section>
</template>
