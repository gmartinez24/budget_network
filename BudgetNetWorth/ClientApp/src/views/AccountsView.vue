<script setup>
import { useFinanceWorkspaceContext } from '../composables/useFinanceWorkspace';

const {
    account,
    balance,
    overview,
    accountClassifications,
    accountEdit,
    investmentHoldings,
    plaidStatus,
    plaidBusy,
    openPlaidLink,
    syncPlaidItem,
    syncAllPlaidItems,
    disconnectPlaidItem,
    plaidTimeLabel,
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

const holdingQuantity = (value) => Number(value).toLocaleString(undefined, {
    maximumFractionDigits: 6
});
</script>

<template>
    <section>
        <section class="panel plaid-panel">
            <div class="panel-heading plaid-heading">
                <div>
                    <div class="plaid-title-row">
                        <h2>Connected Accounts</h2>
                        <span class="plaid-environment">{{ plaidStatus.environment }}</span>
                    </div>
                    <p>Bring in bank activity or investment balances, holdings, and history through Plaid</p>
                </div>
                <div class="plaid-actions">
                    <button
                        v-if="plaidStatus.items.length"
                        class="secondary-button"
                        type="button"
                        :disabled="plaidBusy"
                        @click="syncAllPlaidItems">
                        {{ plaidBusy ? 'Syncing…' : 'Sync All' }}
                    </button>
                    <button
                        class="primary-button"
                        type="button"
                        :disabled="plaidBusy || !plaidStatus.configured"
                        @click="openPlaidLink('banking')">
                        {{ plaidBusy ? 'Working…' : 'Connect Bank' }}
                    </button>
                    <button
                        class="primary-button"
                        type="button"
                        :disabled="plaidBusy || !plaidStatus.configured"
                        @click="openPlaidLink('investments')">
                        {{ plaidBusy ? 'Working…' : 'Connect Investment' }}
                    </button>
                </div>
            </div>

            <div v-if="!plaidStatus.configured" class="plaid-setup-note">
                <strong>Plaid credentials needed</strong>
                <span>Set <code>Plaid__ClientId</code> and <code>Plaid__Secret</code>, then restart the app. Start in Sandbox before switching to Trial.</span>
            </div>
            <div v-else class="plaid-limit-note">
                <span v-if="plaidStatus.environment === 'sandbox'">Sandbox connections use test data and do not consume Trial Item slots.</span>
                <span v-else>{{ plaidStatus.items.length }} currently connected here · Plaid Trial allows 10 lifetime Production Items.</span>
            </div>

            <div v-if="plaidStatus.items.length" class="plaid-item-list">
                <article v-for="item in plaidStatus.items" :key="item.itemId" class="plaid-item">
                    <div class="plaid-item-mark">{{ item.institutionName.slice(0, 1).toUpperCase() }}</div>
                    <div class="plaid-item-main">
                        <div class="plaid-item-name">
                            <strong>{{ item.institutionName }}</strong>
                            <span class="plaid-type-pill">{{ item.connectionType === 'investments' ? 'Investment' : 'Bank' }}</span>
                        </div>
                        <span>Last sync: {{ plaidTimeLabel(item.lastSyncedAt) }}</span>
                        <small v-if="item.lastError" class="bad">{{ item.lastError }}</small>
                    </div>
                    <button class="text-button rule-button" type="button" :disabled="plaidBusy" @click="syncPlaidItem(item)">Sync</button>
                    <button class="text-button" type="button" :disabled="plaidBusy" @click="disconnectPlaidItem(item)">Disconnect</button>
                </article>
            </div>
            <p v-else-if="plaidStatus.configured" class="empty plaid-empty">No institutions connected yet.</p>
        </section>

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
                                <template v-else>
                                    <strong>{{ item.name }}</strong>
                                    <span v-if="item.source === 'Plaid'" class="plaid-source-pill">Plaid</span>
                                </template>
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

        <section v-if="investmentHoldings.length" class="panel holdings-table-panel">
            <div class="panel-heading">
                <div>
                    <h2>Investment Holdings</h2>
                    <p>Latest positions from connected investment accounts</p>
                </div>
            </div>
            <div class="table-wrap">
                <table>
                    <thead>
                        <tr>
                            <th>Security</th>
                            <th>Account</th>
                            <th>Type</th>
                            <th class="amount-cell">Quantity</th>
                            <th class="amount-cell">Price</th>
                            <th class="amount-cell">Value</th>
                            <th class="amount-cell">Cost basis</th>
                            <th>Price as of</th>
                        </tr>
                    </thead>
                    <tbody>
                        <tr v-for="holding in investmentHoldings" :key="`${holding.externalAccountId}-${holding.externalSecurityId}`">
                            <td>
                                <strong>{{ holding.securityName }}</strong>
                                <span v-if="holding.tickerSymbol" class="plaid-source-pill">{{ holding.tickerSymbol }}</span>
                            </td>
                            <td>{{ holding.accountName }}<br><small>{{ holding.institution }}</small></td>
                            <td><span class="pill">{{ holding.securityType || 'Investment' }}</span></td>
                            <td class="amount-cell">{{ holdingQuantity(holding.quantity) }}</td>
                            <td class="amount-cell">{{ money(holding.price) }}</td>
                            <td class="amount-cell"><strong>{{ money(holding.value) }}</strong></td>
                            <td class="amount-cell">{{ holding.costBasis == null ? '—' : money(holding.costBasis) }}</td>
                            <td>{{ holding.priceAsOf ? dateLabel(holding.priceAsOf) : '—' }}</td>
                        </tr>
                    </tbody>
                </table>
            </div>
        </section>
    </section>
</template>
