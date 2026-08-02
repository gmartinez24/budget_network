import { computed, inject, onMounted, provide, reactive, ref } from 'vue';
import { chartColors, commonCategories, transactionKinds } from '../utils/constants';
import { dateLabel, money, percent, today } from '../utils/formatters';

const financeWorkspaceKey = Symbol('financeWorkspace');

export const provideFinanceWorkspace = (workspace) => {
    provide(financeWorkspaceKey, workspace);
};

export const useFinanceWorkspaceContext = () => {
    const workspace = inject(financeWorkspaceKey);
    if (!workspace) {
        throw new Error('Finance workspace context has not been provided.');
    }

    return workspace;
};

export const useFinanceWorkspace = () => {
    const overview = ref({
        monthSpending: 0,
        previousMonthSpending: 0,
        monthIncome: 0,
        yearSpending: 0,
        yearSpendingExcludingTaxes: 0,
        yearTaxesPaid: 0,
        yearGrossIncome: 0,
        yearSavingsInvestments: 0,
        grossSavingsRate: 0,
        cashAvailable: 0,
        currentNetWorth: 0,
        netWorthGrowth: 0,
        accounts: [],
        recentIncomeRecords: [],
        recentPayrollDeductionRecords: [],
        recentSavingsInvestmentRecords: [],
        monthlyCashFlow: [],
        spendingByCategory: [],
        netWorthHistory: [],
        accountTrajectories: [],
        recentTransactions: []
    });
    const transactions = ref([]);
    const categoryRules = ref([]);
    const incomeRecords = ref([]);
    const payrollDeductionRecords = ref([]);
    const savingsInvestmentRecords = ref([]);
    const investmentHoldings = ref([]);
    const goals = ref([]);
    const expenseCategories = ref(commonCategories);
    const accountClassifications = ref(['Cash', 'Investment', 'Retirement', 'Property', 'Credit Card', 'Loan', 'Other']);
    const plaidStatus = ref({ configured: false, environment: 'sandbox', trialItemLimit: 10, items: [] });
    const plaidBusy = ref(false);
    const activeTab = ref('overview');
    const activeOverviewRange = ref('ytd');
    const query = ref('');
    const status = ref('');
    const uploading = ref(false);
    const savingImport = ref(false);
    const lastImportMessage = ref('Ready for CSVs');
    const importPreview = ref([]);
    const newCategory = reactive({
        transactionId: '',
        value: ''
    });
    const upload = reactive({
        institution: '',
        accountName: '',
        file: null,
        treatPositiveAmountsAsExpenses: true
    });
    const manualTransaction = reactive({
        date: today(),
        description: '',
        merchant: '',
        category: 'Misc',
        amount: 0,
        transactionKind: 'Expense',
        accountName: '',
        institution: ''
    });
    const account = reactive({
        name: '',
        type: 'Asset',
        classification: 'Cash',
        institution: '',
        startingBalance: 0
    });
    const balance = reactive({
        accountId: '',
        date: today(),
        balance: 0
    });
    const accountEdit = reactive({
        accountId: '',
        name: '',
        type: 'Asset',
        classification: 'Other',
        institution: '',
        date: today(),
        balance: 0
    });
    const income = reactive({
        date: today(),
        source: '',
        grossIncome: 0,
        healthInsurance: 0,
        dentalInsurance: 0,
        visionInsurance: 0,
        federalTax: 0,
        ficaTax: 0,
        retirement401k: 0
    });
    const payrollDeduction = reactive({
        date: today(),
        description: '',
        category: 'Misc',
        amount: 0,
        source: 'Payroll'
    });
    const savingsInvestment = reactive({
        date: today(),
        accountName: '',
        category: 'Savings',
        description: '',
        amount: 0
    });
    const overviewRangeOptions = [
        { value: '1m', label: '1M' },
        { value: '3m', label: '3M' },
        { value: '6m', label: '6M' },
        { value: 'ytd', label: 'YTD' },
        { value: '1y', label: '1Y' },
        { value: 'all', label: 'All' }
    ];

    const refresh = async () => {
        const [
            overviewResponse,
            transactionsResponse,
            incomeResponse,
            payrollDeductionResponse,
            savingsInvestmentResponse,
            investmentHoldingsResponse,
            goalsResponse,
            expenseCategoriesResponse,
            categoryRulesResponse,
            accountClassificationsResponse,
            plaidStatusResponse
        ] = await Promise.all([
            fetch('/api/overview'),
            fetch('/api/transactions'),
            fetch('/api/income'),
            fetch('/api/payroll-deductions'),
            fetch('/api/savings-investments'),
            fetch('/api/investment-holdings'),
            fetch('/api/goals'),
            fetch('/api/expense-categories'),
            fetch('/api/category-rules'),
            fetch('/api/account-classifications'),
            fetch('/api/plaid/status')
        ]);

        overview.value = await overviewResponse.json();
        transactions.value = await transactionsResponse.json();
        incomeRecords.value = await incomeResponse.json();
        payrollDeductionRecords.value = await payrollDeductionResponse.json();
        savingsInvestmentRecords.value = await savingsInvestmentResponse.json();
        investmentHoldings.value = await investmentHoldingsResponse.json();
        goals.value = await goalsResponse.json();
        expenseCategories.value = await expenseCategoriesResponse.json();
        categoryRules.value = await categoryRulesResponse.json();
        accountClassifications.value = await accountClassificationsResponse.json();
        plaidStatus.value = await plaidStatusResponse.json();

        if (!balance.accountId && overview.value.accounts.length) {
            balance.accountId = overview.value.accounts[0].id;
        }
    };

    const selectFile = (event) => {
        upload.file = event.target.files?.[0] ?? null;
        importPreview.value = [];
        newCategory.transactionId = '';
        newCategory.value = '';
        status.value = '';
    };

    const uploadCsv = async () => {
        if (!upload.file) {
            return;
        }

        uploading.value = true;
        status.value = '';

        const form = new FormData();
        form.append('file', upload.file);
        form.append('institution', upload.institution);
        form.append('accountName', upload.accountName);
        form.append('treatPositiveAmountsAsExpenses', String(upload.treatPositiveAmountsAsExpenses));

        try {
            const response = await fetch('/api/transactions/import/preview', {
                method: 'POST',
                body: form
            });
            const result = await response.json();

            if (!response.ok) {
                throw new Error(result.message ?? 'Import failed.');
            }

            importPreview.value = result.transactions ?? [];
            lastImportMessage.value = `${result.count} ready to review`;
            status.value = `${result.count} transactions parsed. Review and save when ready.`;
        } catch (error) {
            status.value = error.message;
        } finally {
            uploading.value = false;
        }
    };

    const saveImportPreview = async () => {
        if (!importPreview.value.length) {
            status.value = 'Preview a CSV before saving an import.';
            return;
        }

        if (invalidImportPreviewRows.value.length) {
            status.value = `${invalidImportPreviewRows.value.length} preview row${invalidImportPreviewRows.value.length === 1 ? '' : 's'} need date, description, category, and nonzero amount.`;
            return;
        }

        savingImport.value = true;
        status.value = '';

        try {
            const response = await fetch('/api/transactions/import/commit', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({
                    transactions: importPreview.value.map(transaction => ({
                        ...transaction,
                        amount: Number(transaction.amount)
                    }))
                })
            });
            const result = await response.json();

            if (!response.ok) {
                throw new Error(result.message ?? 'Could not save import.');
            }

            lastImportMessage.value = `${result.imported} added, ${result.skippedDuplicates} duplicate`;
            status.value = `${result.imported} transactions saved. ${result.skippedDuplicates} duplicate rows skipped.`;
            upload.file = null;
            importPreview.value = [];
            newCategory.transactionId = '';
            newCategory.value = '';
            await refresh();
        } catch (error) {
            status.value = error.message;
        } finally {
            savingImport.value = false;
        }
    };

    const discardImportPreview = () => {
        importPreview.value = [];
        newCategory.transactionId = '';
        newCategory.value = '';
        lastImportMessage.value = 'Import preview discarded';
        status.value = 'Import preview discarded. No transactions were saved.';
    };

    const removePreviewTransaction = (transaction) => {
        importPreview.value = importPreview.value.filter(item => item.id !== transaction.id);
        if (newCategory.transactionId === transaction.id) {
            newCategory.transactionId = '';
            newCategory.value = '';
        }
    };

    const saveManualTransaction = async () => {
        const rawAmount = Number(manualTransaction.amount);
        if (!manualTransaction.description.trim()) {
            status.value = 'Description is required.';
            return;
        }

        if (!rawAmount || Number.isNaN(rawAmount)) {
            status.value = 'Amount must be nonzero.';
            return;
        }

        const kind = manualTransaction.transactionKind || 'Expense';
        const amount = kind === 'Expense'
            ? -Math.abs(rawAmount)
            : ['Income', 'Refund'].includes(kind)
                ? Math.abs(rawAmount)
                : rawAmount;

        const response = await fetch('/api/transactions', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({
                date: manualTransaction.date,
                description: manualTransaction.description,
                merchant: manualTransaction.merchant,
                category: manualTransaction.category,
                amount,
                transactionKind: kind,
                accountName: manualTransaction.accountName,
                institution: manualTransaction.institution
            })
        });
        const result = await response.json();

        if (!response.ok) {
            status.value = result.message ?? 'Could not save transaction.';
            return;
        }

        status.value = `${money(result.amount)} transaction saved.`;
        await refresh();
    };

    const deleteTransaction = async (transaction) => {
        const confirmed = window.confirm(`Delete "${transaction.description}" from ${dateLabel(transaction.date)}?`);
        if (!confirmed) {
            return;
        }

        try {
            const response = await fetch(`/api/transactions/${transaction.id}`, {
                method: 'DELETE'
            });

            if (response.ok) {
                status.value = 'Transaction deleted.';
                await refresh();
                return;
            }

            status.value = response.status === 404
                ? 'Transaction was already gone. Refreshing the list.'
                : `Could not delete transaction. Server returned ${response.status}.`;
            await refresh();
        } catch (error) {
            status.value = `Could not delete transaction. ${error.message}`;
        }
    };

    const recategorizeTransaction = async (transaction, category) => {
        const value = category.trim();
        if (!value || value === transaction.category) {
            return false;
        }

        const response = await fetch(`/api/transactions/${transaction.id}/category`, {
            method: 'PUT',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ category: value })
        });
        const result = await response.json();

        if (response.ok) {
            status.value = `${result.updatedTransactions} similar transaction${result.updatedTransactions === 1 ? '' : 's'} categorized as ${value}.`;
            await refresh();
            return true;
        }

        status.value = result.message ?? 'Could not update category.';
        return false;
    };

    const chooseTransactionCategory = async (transaction, category) => {
        if (category === '__new__') {
            newCategory.transactionId = transaction.id;
            newCategory.value = '';
            return;
        }

        newCategory.transactionId = '';
        newCategory.value = '';
        await recategorizeTransaction(transaction, category);
    };

    const saveNewCategory = async (transaction) => {
        const saved = await recategorizeTransaction(transaction, newCategory.value);
        if (saved) {
            newCategory.transactionId = '';
            newCategory.value = '';
        }
    };

    const choosePreviewCategory = (transaction, category) => {
        if (category === '__new__') {
            newCategory.transactionId = transaction.id;
            newCategory.value = '';
            return;
        }

        transaction.category = category;
        newCategory.transactionId = '';
        newCategory.value = '';
    };

    const savePreviewNewCategory = (transaction) => {
        const value = newCategory.value.trim();
        if (!value) {
            status.value = 'Enter a category name before adding it.';
            return;
        }

        transaction.category = value;
        newCategory.transactionId = '';
        newCategory.value = '';
    };

    const cancelNewCategory = () => {
        newCategory.transactionId = '';
        newCategory.value = '';
    };

    const isAddingCategory = (transaction) => newCategory.transactionId === transaction.id;

    const categorySelectValue = (transaction) =>
        knownCategories.value.includes(transaction.category) ? transaction.category : '';

    const categoryOptionKey = (transaction, category) => `${transaction.id}-${category}`;

    const categorySelectLabel = (transaction) =>
        isAddingCategory(transaction) ? 'New category' : transaction.category;

    const categorySelectTitle = (transaction) =>
        `Category for ${transaction.description}`;

    const newCategoryInputTitle = (transaction) =>
        `New category for ${transaction.description}`;

    const newCategoryPlaceholder = (transaction) =>
        transaction.category ? `New category, not ${transaction.category}` : 'New category';

    const saveCategoryRuleForTransaction = async (transaction) => {
        const category = transaction.category?.trim();
        if (!category) {
            status.value = 'Choose a category before saving a rule.';
            return;
        }

        const response = await fetch(`/api/transactions/${transaction.id}/category`, {
            method: 'PUT',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({
                category,
                saveAsRule: true,
                matchTarget: transaction.merchant ? 'Merchant' : 'Description'
            })
        });
        const result = await response.json();

        if (response.ok) {
            const match = result.rule?.matchText ?? transaction.merchant ?? transaction.description;
            status.value = `Rule saved for "${match}" as ${category}. ${result.updatedTransactions} matching transaction${result.updatedTransactions === 1 ? '' : 's'} updated.`;
            await refresh();
            return;
        }

        status.value = result.message ?? 'Could not save category rule.';
    };

    const deleteCategoryRule = async (rule) => {
        const response = await fetch(`/api/category-rules/${rule.id}`, {
            method: 'DELETE'
        });

        if (response.ok) {
            status.value = 'Category rule deleted.';
            await refresh();
            return;
        }

        status.value = 'Could not delete category rule.';
    };

    const clearTransactions = async () => {
        if (!transactions.value.length) {
            status.value = 'No imported transactions to clear.';
            return;
        }

        const confirmed = window.confirm(`Delete all ${transactions.value.length} imported transactions? Account balances will stay untouched.`);
        if (!confirmed) {
            return;
        }

        try {
            const response = await fetch('/api/transactions', {
                method: 'DELETE'
            });

            if (response.ok) {
                const result = await safeJson(response);
                lastImportMessage.value = 'Transactions cleared';
                status.value = `${result.deleted ?? transactions.value.length} imported transactions deleted.`;
                await refresh();
                return;
            }

            if (response.status === 404 || response.status === 405) {
                await clearTransactionsIndividually();
                return;
            }

            const result = await safeJson(response);
            status.value = result.message ?? `Could not clear transactions. Server returned ${response.status}.`;
        } catch (error) {
            status.value = `Could not clear transactions. ${error.message}`;
        }
    };

    const clearTransactionsIndividually = async () => {
        let deleted = 0;
        let failed = 0;
        const ids = transactions.value.map(transaction => transaction.id);

        for (const id of ids) {
            const response = await fetch(`/api/transactions/${id}`, {
                method: 'DELETE'
            });

            if (response.ok || response.status === 404) {
                deleted++;
            } else {
                failed++;
            }
        }

        lastImportMessage.value = failed ? 'Some deletes failed' : 'Transactions cleared';
        status.value = failed
            ? `${deleted} transactions deleted. ${failed} could not be deleted.`
            : `${deleted} imported transactions deleted.`;
        await refresh();
    };

    const safeJson = async (response) => {
        const text = await response.text();
        if (!text) {
            return {};
        }

        try {
            return JSON.parse(text);
        } catch {
            return {};
        }
    };

    const saveIncome = async () => {
        if (Number(income.grossIncome) <= 0) {
            status.value = 'Gross income is required.';
            return;
        }

        const response = await fetch('/api/income/payroll', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({
                date: income.date,
                description: income.source,
                grossIncome: Number(income.grossIncome),
                healthInsurance: Number(income.healthInsurance),
                dentalInsurance: Number(income.dentalInsurance),
                visionInsurance: Number(income.visionInsurance),
                federalTax: Number(income.federalTax),
                ficaTax: Number(income.ficaTax),
                retirement401k: Number(income.retirement401k)
            })
        });
        const result = await response.json();

        if (!response.ok) {
            status.value = result.message ?? 'Could not save income.';
            return;
        }

        status.value = `${money(result.income.grossIncome)} gross income saved with ${result.deductions.length} deduction${result.deductions.length === 1 ? '' : 's'}${result.retirementSavings ? ' and a 401k saving entry' : ''}.`;
        income.source = '';
        income.grossIncome = 0;
        income.healthInsurance = 0;
        income.dentalInsurance = 0;
        income.visionInsurance = 0;
        income.federalTax = 0;
        income.ficaTax = 0;
        income.retirement401k = 0;
        await refresh();
    };

    const deleteIncome = async (record) => {
        const confirmed = window.confirm(`Delete ${money(record.grossIncome)} income from ${dateLabel(record.date)}? Any deductions and 401k savings linked to this payroll entry will also be deleted.`);
        if (!confirmed) {
            return;
        }

        const response = await fetch(`/api/income/${record.id}`, {
            method: 'DELETE'
        });

        if (response.ok) {
            status.value = 'Income record deleted.';
            await refresh();
            return;
        }

        status.value = 'Could not delete income record.';
    };

    const savePayrollDeduction = async () => {
        if (Number(payrollDeduction.amount) <= 0) {
            status.value = 'Payroll deduction amount is required.';
            return;
        }

        const response = await fetch('/api/payroll-deductions', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({
                date: payrollDeduction.date,
                description: payrollDeduction.description,
                category: payrollDeduction.category,
                amount: Number(payrollDeduction.amount),
                source: payrollDeduction.source
            })
        });
        const result = await response.json();

        if (!response.ok) {
            status.value = result.message ?? 'Could not save payroll deduction.';
            return;
        }

        status.value = `${money(result.amount)} payroll deduction added to spending.`;
        await refresh();
    };

    const deletePayrollDeduction = async (record) => {
        const confirmed = window.confirm(`Delete ${money(record.amount)} ${record.category} deduction from ${dateLabel(record.date)}?`);
        if (!confirmed) {
            return;
        }

        const response = await fetch(`/api/payroll-deductions/${record.id}`, {
            method: 'DELETE'
        });

        if (response.ok) {
            status.value = 'Payroll deduction deleted.';
            await refresh();
            return;
        }

        status.value = 'Could not delete payroll deduction.';
    };

    const saveSavingsInvestment = async () => {
        if (Number(savingsInvestment.amount) <= 0) {
            status.value = 'Savings or investment amount is required.';
            return;
        }

        const response = await fetch('/api/savings-investments', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({
                date: savingsInvestment.date,
                accountName: savingsInvestment.accountName,
                category: savingsInvestment.category,
                description: savingsInvestment.description,
                amount: Number(savingsInvestment.amount)
            })
        });
        const result = await response.json();

        if (!response.ok) {
            status.value = result.message ?? 'Could not save savings/investment entry.';
            return;
        }

        status.value = `${money(result.amount)} saved/invested.`;
        await refresh();
    };

    const deleteSavingsInvestment = async (record) => {
        const confirmed = window.confirm(`Delete ${money(record.amount)} from ${dateLabel(record.date)}?`);
        if (!confirmed) {
            return;
        }

        const response = await fetch(`/api/savings-investments/${record.id}`, {
            method: 'DELETE'
        });

        if (response.ok) {
            status.value = 'Savings/investment entry deleted.';
            await refresh();
            return;
        }

        status.value = 'Could not delete savings/investment entry.';
    };

    const saveGoal = async (goal, goalId = '') => {
        if (!goal.name?.trim() || Number(goal.targetAmount) <= 0) {
            status.value = 'Goal name and target amount are required.';
            return false;
        }

        const response = await fetch(goalId ? `/api/goals/${goalId}` : '/api/goals', {
            method: goalId ? 'PUT' : 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({
                name: goal.name,
                targetAmount: Number(goal.targetAmount),
                targetDate: goal.targetDate || null,
                notes: goal.notes || '',
                linkedAccountIds: [...(goal.linkedAccountIds ?? [])]
            })
        });
        const result = await safeJson(response);

        if (!response.ok) {
            status.value = result.message ?? 'Could not save goal.';
            return false;
        }

        status.value = `${result.name} goal ${goalId ? 'updated' : 'created'}.`;
        await refresh();
        return true;
    };

    const deleteGoal = async (goal) => {
        const confirmed = window.confirm(`Delete the ${goal.name} goal and its manual contribution history?`);
        if (!confirmed) {
            return false;
        }

        const response = await fetch(`/api/goals/${goal.id}`, { method: 'DELETE' });
        if (!response.ok) {
            status.value = 'Could not delete goal.';
            return false;
        }

        status.value = `${goal.name} goal deleted.`;
        await refresh();
        return true;
    };

    const addGoalContribution = async (goalId, contribution) => {
        if (Number(contribution.amount) <= 0) {
            status.value = 'Contribution amount must be greater than zero.';
            return false;
        }

        const response = await fetch(`/api/goals/${goalId}/contributions`, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({
                date: contribution.date,
                amount: Number(contribution.amount),
                note: contribution.note || ''
            })
        });
        const result = await safeJson(response);

        if (!response.ok) {
            status.value = result.message ?? 'Could not add contribution.';
            return false;
        }

        status.value = `${money(result.amount)} added toward your goal.`;
        await refresh();
        return true;
    };

    const deleteGoalContribution = async (goalId, contribution) => {
        const response = await fetch(`/api/goals/${goalId}/contributions/${contribution.id}`, {
            method: 'DELETE'
        });
        if (!response.ok) {
            status.value = 'Could not remove contribution.';
            return false;
        }

        status.value = 'Manual contribution removed.';
        await refresh();
        return true;
    };

    const saveGoalMilestone = async (goalId, milestone, milestoneId = '') => {
        if (!milestone.name?.trim() || Number(milestone.targetAmount) <= 0) {
            status.value = 'Milestone name and amount are required.';
            return false;
        }

        const url = milestoneId
            ? `/api/goals/${goalId}/milestones/${milestoneId}`
            : `/api/goals/${goalId}/milestones`;
        const response = await fetch(url, {
            method: milestoneId ? 'PUT' : 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({
                name: milestone.name,
                targetAmount: Number(milestone.targetAmount)
            })
        });
        const result = await safeJson(response);

        if (!response.ok) {
            status.value = result.message ?? 'Could not save milestone.';
            return false;
        }

        status.value = `${result.name} milestone saved.`;
        await refresh();
        return true;
    };

    const deleteGoalMilestone = async (goalId, milestone) => {
        const response = await fetch(`/api/goals/${goalId}/milestones/${milestone.id}`, {
            method: 'DELETE'
        });
        if (!response.ok) {
            status.value = 'Could not delete milestone.';
            return false;
        }

        status.value = 'Milestone deleted.';
        await refresh();
        return true;
    };

    const saveAccount = async () => {
        if (!account.name.trim()) {
            status.value = 'Account name is required.';
            return;
        }

        const response = await fetch('/api/accounts', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({
                name: account.name,
                type: account.type,
                classification: account.classification,
                institution: account.institution
            })
        });
        const result = await response.json();

        if (!response.ok) {
            status.value = result.message ?? 'Could not create account.';
            return;
        }

        if (Number(account.startingBalance) > 0) {
            await fetch(`/api/accounts/${result.id}/snapshots`, {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({
                    date: today(),
                    balance: Number(account.startingBalance)
                })
            });
        }

        status.value = `${result.name} account saved.`;
        balance.accountId = result.id;
        account.name = '';
        account.institution = '';
        account.startingBalance = 0;
        await refresh();
    };

    const openPlaidLink = async (connectionType = 'banking') => {
        if (!window.Plaid) {
            status.value = 'Plaid Link could not load. Check your internet connection and try again.';
            return;
        }

        plaidBusy.value = true;
        status.value = '';
        try {
            const response = await fetch('/api/plaid/link-token', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ connectionType })
            });
            const result = await safeJson(response);
            if (!response.ok) {
                throw new Error(result.message ?? 'Could not start Plaid Link.');
            }

            let handler;
            handler = window.Plaid.create({
                token: result.linkToken,
                onSuccess: async (publicToken, metadata) => {
                    handler.destroy();
                    await exchangePlaidToken(publicToken, metadata, connectionType);
                },
                onExit: (error) => {
                    handler.destroy();
                    plaidBusy.value = false;
                    if (error) {
                        status.value = error.display_message || error.error_message || 'Plaid Link closed with an error.';
                    }
                }
            });
            handler.open();
        } catch (error) {
            plaidBusy.value = false;
            status.value = error.message;
        }
    };

    const exchangePlaidToken = async (publicToken, metadata, connectionType) => {
        plaidBusy.value = true;
        try {
            const response = await fetch('/api/plaid/exchange', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({
                    publicToken,
                    institutionId: metadata?.institution?.institution_id ?? '',
                    institutionName: metadata?.institution?.name ?? 'Connected institution',
                    connectionType
                })
            });
            const result = await safeJson(response);
            if (!response.ok) {
                throw new Error(result.message ?? 'The institution connected, but its first sync failed.');
            }

            const holdingsMessage = result.holdingsUpdated ? ` and ${result.holdingsUpdated} holdings` : '';
            status.value = `${result.accountsUpdated} accounts connected, ${result.transactionsAdded} transactions added${holdingsMessage}.`;
            await refresh();
        } catch (error) {
            status.value = error.message;
            await refresh();
        } finally {
            plaidBusy.value = false;
        }
    };

    const syncPlaidItem = async (item) => {
        plaidBusy.value = true;
        status.value = `Syncing ${item.institutionName}…`;
        try {
            const response = await fetch(`/api/plaid/items/${encodeURIComponent(item.itemId)}/sync`, {
                method: 'POST'
            });
            const result = await safeJson(response);
            if (!response.ok) {
                throw new Error(result.message ?? 'Plaid sync failed.');
            }

            const holdingsMessage = result.holdingsUpdated ? `, ${result.holdingsUpdated} holdings` : '';
            status.value = `${item.institutionName} synced: ${result.accountsUpdated} balances${holdingsMessage}, ${result.transactionsAdded} new, ${result.transactionsModified} updated, ${result.transactionsRemoved} removed.`;
            await refresh();
        } catch (error) {
            status.value = error.message;
            await refresh();
        } finally {
            plaidBusy.value = false;
        }
    };

    const syncAllPlaidItems = async () => {
        for (const item of plaidStatus.value.items) {
            await syncPlaidItem(item);
        }
    };

    const disconnectPlaidItem = async (item) => {
        const confirmed = window.confirm(`Disconnect ${item.institutionName} from Plaid? Imported history stays in this app, and Plaid Trial does not restore the lifetime Item slot.`);
        if (!confirmed) {
            return;
        }

        plaidBusy.value = true;
        try {
            const response = await fetch(`/api/plaid/items/${encodeURIComponent(item.itemId)}`, {
                method: 'DELETE'
            });
            const result = await safeJson(response);
            if (!response.ok) {
                throw new Error(result.message ?? 'Could not disconnect the Plaid Item.');
            }

            status.value = `${item.institutionName} disconnected. Existing accounts and transactions were kept.`;
            await refresh();
        } catch (error) {
            status.value = error.message;
        } finally {
            plaidBusy.value = false;
        }
    };

    const plaidTimeLabel = (value) => value
        ? new Date(value).toLocaleString('en-US', { dateStyle: 'medium', timeStyle: 'short' })
        : 'Never synced';

    const saveAccountSnapshot = async () => {
        if (!balance.accountId) {
            status.value = 'Choose an account first.';
            return;
        }

        const response = await fetch(`/api/accounts/${balance.accountId}/snapshots`, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({
                date: balance.date,
                balance: Number(balance.balance)
            })
        });
        const result = await response.json();

        if (response.ok) {
            status.value = `Balance snapshot saved for ${dateLabel(result.date)}.`;
            await refresh();
        } else {
            status.value = result.message ?? 'Could not save balance snapshot.';
        }
    };

    const editAccount = (item) => {
        accountEdit.accountId = item.id;
        accountEdit.name = item.name;
        accountEdit.type = item.type;
        accountEdit.classification = item.classification || 'Other';
        accountEdit.institution = item.institution || '';
        accountEdit.date = item.lastUpdated ?? today();
        accountEdit.balance = Number(item.currentBalance ?? 0);
    };

    const cancelAccountEdit = () => {
        accountEdit.accountId = '';
        accountEdit.name = '';
        accountEdit.type = 'Asset';
        accountEdit.classification = 'Other';
        accountEdit.institution = '';
        accountEdit.date = today();
        accountEdit.balance = 0;
    };

    const isEditingAccount = (item) => accountEdit.accountId === item.id;

    const saveAccountEdit = async (item) => {
        if (!accountEdit.name.trim()) {
            status.value = 'Account name is required.';
            return;
        }

        if (Number(accountEdit.balance) < 0) {
            status.value = 'Enter account balances as positive numbers. Liability accounts are subtracted automatically.';
            return;
        }

        const response = await fetch(`/api/accounts/${item.id}`, {
            method: 'PUT',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({
                name: accountEdit.name,
                type: accountEdit.type,
                classification: accountEdit.classification,
                institution: accountEdit.institution,
                balanceDate: accountEdit.date || today(),
                balance: Number(accountEdit.balance)
            })
        });
        const result = await response.json();

        if (response.ok) {
            status.value = `${result.name} account updated.`;
            cancelAccountEdit();
            await refresh();
            return;
        }

        status.value = result.message ?? 'Could not update account.';
    };

    const deleteAccount = async (item) => {
        const confirmed = window.confirm(`Delete ${item.name}? This removes the account and its balance history.`);
        if (!confirmed) {
            return;
        }

        const response = await fetch(`/api/accounts/${item.id}`, {
            method: 'DELETE'
        });

        if (response.ok) {
            status.value = `${item.name} account deleted.`;
            if (balance.accountId === item.id) {
                balance.accountId = '';
            }

            if (accountEdit.accountId === item.id) {
                cancelAccountEdit();
            }

            await refresh();
            return;
        }

        status.value = response.status === 404
            ? 'Account was already gone.'
            : 'Could not delete account.';
    };

    const filteredTransactions = computed(() => {
        const value = query.value.trim().toLowerCase();
        if (!value) {
            return transactions.value;
        }

        return transactions.value.filter(transaction =>
            `${transaction.description} ${transaction.category} ${transaction.accountName} ${transaction.institution}`
                .toLowerCase()
                .includes(value));
    });

    const knownCategories = computed(() => {
        return [...new Set([
            ...expenseCategories.value,
            ...transactions.value.map(transaction => transaction.category).filter(Boolean),
            ...importPreview.value.map(transaction => transaction.category).filter(Boolean),
            ...payrollDeductionRecords.value.map(record => record.category).filter(Boolean)
        ])].sort((left, right) => left.localeCompare(right));
    });

    const invalidImportPreviewRows = computed(() =>
        importPreview.value.filter(transaction =>
            !transaction.date
            || !transaction.description?.trim()
            || !transaction.category?.trim()
            || Number(transaction.amount) === 0
            || Number.isNaN(Number(transaction.amount))));

    const importPreviewDebits = computed(() =>
        importPreview.value
            .filter(transaction => Number(transaction.amount) < 0)
            .reduce((total, transaction) => total + Math.abs(Number(transaction.amount)), 0));

    const importPreviewCredits = computed(() =>
        importPreview.value
            .filter(transaction => Number(transaction.amount) > 0)
            .reduce((total, transaction) => total + Number(transaction.amount), 0));

    const importPreviewByCategory = computed(() => {
        const totals = new Map();
        for (const transaction of importPreview.value) {
            const category = transaction.category?.trim() || 'Uncategorized';
            const amount = Math.abs(Number(transaction.amount) || 0);
            totals.set(category, (totals.get(category) ?? 0) + amount);
        }

        return [...totals.entries()]
            .map(([category, amount]) => ({ category, amount }))
            .sort((left, right) => right.amount - left.amount)
            .slice(0, 6);
    });

    const overviewRangeStart = computed(() => {
        const now = new Date();
        const currentMonth = new Date(now.getFullYear(), now.getMonth(), 1, 12);

        if (activeOverviewRange.value === 'all') {
            return earliestOverviewDate.value;
        }

        if (activeOverviewRange.value === 'ytd') {
            return new Date(now.getFullYear(), 0, 1, 12);
        }

        const months = {
            '1m': 1,
            '3m': 3,
            '6m': 6,
            '1y': 12
        }[activeOverviewRange.value] ?? 6;
        return new Date(currentMonth.getFullYear(), currentMonth.getMonth() - months + 1, 1, 12);
    });

    const overviewRangeStartIso = computed(() =>
        overviewRangeStart.value ? dateToIso(overviewRangeStart.value) : '');

    const overviewRangeLabel = computed(() =>
        overviewRangeOptions.find(option => option.value === activeOverviewRange.value)?.label ?? 'YTD');

    const earliestOverviewDate = computed(() => {
        const dates = [
            ...transactions.value.map(transaction => transaction.date),
            ...incomeRecords.value.map(record => record.date),
            ...payrollDeductionRecords.value.map(record => record.date),
            ...overview.value.netWorthHistory.map(point => point.date),
            ...overview.value.accountTrajectories.flatMap(series => series.points.map(point => point.date))
        ].filter(Boolean).sort();

        return dates.length ? parseDate(dates[0]) : new Date(new Date().getFullYear(), 0, 1, 12);
    });

    const rangedMonthlyCashFlow = computed(() => {
        const start = overviewRangeStart.value;
        const end = new Date();
        const firstMonth = new Date(start.getFullYear(), start.getMonth(), 1, 12);
        const lastMonth = new Date(end.getFullYear(), end.getMonth(), 1, 12);
        const points = [];

        for (let month = firstMonth; month <= lastMonth; month = new Date(month.getFullYear(), month.getMonth() + 1, 1, 12)) {
            const monthIso = dateToIso(month);
            const nextMonth = new Date(month.getFullYear(), month.getMonth() + 1, 1, 12);
            const nextMonthIso = dateToIso(nextMonth);
            const monthTransactions = transactions.value.filter(transaction =>
                transaction.date >= monthIso && transaction.date < nextMonthIso);
            const monthPayrollDeductions = payrollDeductionRecords.value.filter(record =>
                record.date >= monthIso && record.date < nextMonthIso);
            const income = incomeRecords.value
                .filter(record => record.date >= monthIso && record.date < nextMonthIso)
                .reduce((total, record) => total + Number(record.grossIncome), 0);
            const spending = spendingTotal(monthTransactions, monthPayrollDeductions);

            points.push({
                month: month.toLocaleDateString('en-US', { month: 'short', year: 'numeric' }),
                income,
                spending,
                net: income - spending
            });
        }

        return points;
    });

    const rangedSpendingByCategory = computed(() => {
        const startIso = overviewRangeStartIso.value;
        const totals = new Map();
        const addAmount = (category, amount) => {
            if (!category || isTaxes(category)) {
                return;
            }

            totals.set(category, (totals.get(category) ?? 0) + amount);
        };

        transactions.value
            .filter(transaction => transaction.date >= startIso
                && !isCashFlowNeutral(transaction)
                && Number(transaction.amount) < 0)
            .forEach(transaction => addAmount(transaction.category, Math.abs(Number(transaction.amount))));

        payrollDeductionRecords.value
            .filter(record => record.date >= startIso && Number(record.amount) > 0)
            .forEach(record => addAmount(record.category, Number(record.amount)));

        return [...totals.entries()]
            .map(([category, amount]) => ({ category, amount }))
            .sort((left, right) => right.amount - left.amount)
            .slice(0, 8);
    });

    const monthlyMax = computed(() => {
        const values = rangedMonthlyCashFlow.value.flatMap(point => [point.income, point.spending]);
        return Math.max(...values, 1);
    });

    const spendingTrend = computed(() => {
        return `${money(overview.value.yearSpending)} spent in ${new Date().getFullYear()}`;
    });

    const spendingTrendClass = computed(() =>
        overview.value.yearGrossIncome === 0 || overview.value.yearSpending <= overview.value.yearGrossIncome ? 'good' : 'bad');

    const savingsRateText = computed(() => {
        if (overview.value.yearGrossIncome <= 0) {
            return 'Add income to calculate';
        }

        return `${money(overview.value.yearSavingsInvestments)} saved from ${money(overview.value.yearGrossIncome)} gross`;
    });

    const savingsRateClass = computed(() => overview.value.grossSavingsRate >= 0.15 ? 'good' : 'bad');

    const netWorthGrowth = computed(() => {
        const growth = overview.value.netWorthGrowth;
        if (growth === 0) {
            return 'No prior account snapshot';
        }

        return `${growth > 0 ? '+' : ''}${money(growth)} since prior snapshot date`;
    });

    const growthClass = computed(() => overview.value.netWorthGrowth >= 0 ? 'good' : 'bad');

    const rangedNetWorthHistory = computed(() =>
        includePreviousPoint(overview.value.netWorthHistory, overviewRangeStartIso.value));

    const rangedAccountTrajectories = computed(() =>
        overview.value.accountTrajectories
            .map(series => ({
                ...series,
                points: includePreviousPoint(series.points, overviewRangeStartIso.value)
            }))
            .filter(series => series.points.length));

    const chartBounds = computed(() => {
        const values = [
            ...rangedNetWorthHistory.value.map(point => Number(point.netWorth)),
            ...rangedAccountTrajectories.value.flatMap(series => series.points.map(point => Number(point.signedBalance)))
        ];

        if (!values.length) {
            return { min: 0, max: 1 };
        }

        const min = Math.min(...values, 0);
        const max = Math.max(...values, 1);
        return { min, max: max === min ? max + 1 : max };
    });

    const chartDates = computed(() => {
        return [
            ...rangedNetWorthHistory.value.map(point => point.date),
            ...rangedAccountTrajectories.value.flatMap(series => series.points.map(point => point.date))
        ]
            .filter((value, index, source) => source.indexOf(value) === index)
            .sort();
    });

    const chartArea = {
        left: 58,
        right: 616,
        top: 32,
        bottom: 224
    };

    const scalePoint = (date, value) => {
        const dates = chartDates.value;
        const dateIndex = Math.max(dates.indexOf(date), 0);
        const width = chartArea.right - chartArea.left;
        const x = dates.length <= 1 ? chartArea.left + width / 2 : chartArea.left + (dateIndex / (dates.length - 1)) * width;
        const { min, max } = chartBounds.value;
        const y = chartArea.bottom - ((Number(value) - min) / (max - min)) * (chartArea.bottom - chartArea.top);
        return { x, y };
    };

    const chartSeries = computed(() => {
        const series = [];

        if (overview.value.netWorthHistory.length) {
            series.push({
                name: 'Total net worth',
                color: chartColors[0],
                width: 5,
                path: pathFor(rangedNetWorthHistory.value.map(point => ({
                    date: point.date,
                    value: point.netWorth
                })))
            });
        }

        rangedAccountTrajectories.value.forEach((accountSeries, index) => {
            series.push({
                name: accountSeries.name,
                color: chartColors[(index + 1) % chartColors.length],
                width: 3,
                path: pathFor(accountSeries.points.map(point => ({
                    date: point.date,
                    value: point.signedBalance
                })))
            });
        });

        return series.filter(seriesItem => seriesItem.path);
    });

    const chartDots = computed(() => {
        return chartSeries.value.flatMap(series =>
            pointsFromPathSource(series.name)
                .map(point => {
                    const scaled = scalePoint(point.date, point.value);
                    return {
                        key: `${series.name}-${point.date}-${point.value}`,
                        color: series.color,
                        x: scaled.x,
                        y: scaled.y
                    };
                }));
    });

    const chartDateLabels = computed(() => {
        const dates = chartDates.value;
        if (!dates.length) {
            return [];
        }

        const maxLabels = Math.min(4, dates.length);
        return [...new Set(Array.from({ length: maxLabels }, (_, index) =>
            dates.length === 1 ? 0 : Math.round((index / (maxLabels - 1)) * (dates.length - 1))))]
            .map(index => {
                const scaled = scalePoint(dates[index], chartBounds.value.min);
                return {
                    key: `date-${dates[index]}`,
                    x: scaled.x,
                    label: axisDateLabel(dates[index])
                };
            });
    });

    const chartValueLabels = computed(() => {
        const { min, max } = chartBounds.value;
        const mid = min + (max - min) / 2;
        return [
            { key: 'max', value: max, y: chartArea.top },
            { key: 'mid', value: mid, y: chartArea.top + (chartArea.bottom - chartArea.top) / 2 },
            { key: 'min', value: min, y: chartArea.bottom }
        ].map(item => ({
            ...item,
            label: compactMoney(item.value)
        }));
    });

    const categorySpendingTotal = computed(() =>
        rangedSpendingByCategory.value
            .reduce((total, category) => total + Number(category.amount), 0));

    const pointsFromPathSource = (seriesName) => {
        if (seriesName === 'Total net worth') {
            return rangedNetWorthHistory.value.map(point => ({
                date: point.date,
                value: point.netWorth
            }));
        }

        const accountSeries = rangedAccountTrajectories.value.find(series => series.name === seriesName);
        return accountSeries?.points.map(point => ({
            date: point.date,
            value: point.signedBalance
        })) ?? [];
    };

    const pathFor = (points) => {
        if (!points.length) {
            return '';
        }

        return points
            .map((point, index) => {
                const scaled = scalePoint(point.date, point.value);
                return `${index === 0 ? 'M' : 'L'} ${scaled.x.toFixed(1)} ${scaled.y.toFixed(1)}`;
            })
            .join(' ');
    };

    const barHeight = (value, max) => {
        const denominator = Number(max?.value ?? max ?? 1);
        return `${Math.max((Number(value) / denominator) * 100, value > 0 ? 5 : 0)}%`;
    };

    const dateToIso = (date) => date.toISOString().slice(0, 10);

    const parseDate = (value) => new Date(`${value}T12:00:00`);

    const axisDateLabel = (value) => parseDate(value).toLocaleDateString('en-US', {
        month: 'short',
        year: chartDates.value.some(date => parseDate(date).getFullYear() !== new Date().getFullYear()) ? '2-digit' : undefined
    });

    const compactMoney = (value) => {
        const absolute = Math.abs(Number(value));
        if (absolute >= 1000000) {
            return `$${(Number(value) / 1000000).toFixed(1)}M`;
        }

        if (absolute >= 1000) {
            return `$${Math.round(Number(value) / 1000)}K`;
        }

        return money(value);
    };

    const includePreviousPoint = (points, startIso) => {
        if (!startIso || activeOverviewRange.value === 'all') {
            return [...points];
        }

        const sorted = [...points].sort((left, right) => String(left.date).localeCompare(String(right.date)));
        const previous = [...sorted].reverse().find(point => point.date < startIso);
        const visible = sorted.filter(point => point.date >= startIso);
        return previous && visible.length ? [previous, ...visible] : visible;
    };

    const isCashFlowNeutral = (transaction) => {
        if (transaction.isCashFlowNeutral
            || transaction.transactionKind === 'Card payment'
            || transaction.transactionKind === 'Transfer') {
            return true;
        }

        const text = `${transaction.description} ${transaction.category}`.toLowerCase();
        return Number(transaction.amount) > 0
            && [
                'payment made',
                'thank you',
                'mobile payment',
                'online payment',
                'internet payment',
                'automatic payment',
                'autopay',
                'auto pay',
                'cardmember payment',
                'payment received',
                'ach payment'
            ].some(value => text.includes(value));
    };

    const isTaxes = (category) => String(category).toLowerCase() === 'taxes';

    const spendingTotal = (transactionItems, payrollItems) =>
        transactionItems
            .filter(transaction => !isCashFlowNeutral(transaction) && Number(transaction.amount) < 0)
            .reduce((total, transaction) => total + Math.abs(Number(transaction.amount)), 0)
        + payrollItems
            .filter(record => Number(record.amount) > 0)
            .reduce((total, record) => total + Number(record.amount), 0);

    const amountClass = (transaction) => {
        if (transaction.isCashFlowNeutral
            || transaction.transactionKind === 'Card payment'
            || transaction.transactionKind === 'Transfer') {
            return 'neutral';
        }

        return transaction.amount < 0 ? 'bad' : 'good';
    };

    const matchTargetLabel = (value) => {
        if (value === 'Merchant') {
            return 'Merchant';
        }

        if (value === 'Description') {
            return 'Description';
        }

        return 'Merchant or description';
    };

    onMounted(refresh);

    return {
        overview,
        transactions,
        categoryRules,
        incomeRecords,
        payrollDeductionRecords,
        savingsInvestmentRecords,
        investmentHoldings,
        goals,
        expenseCategories,
        accountClassifications,
        plaidStatus,
        plaidBusy,
        activeTab,
        activeOverviewRange,
        overviewRangeOptions,
        overviewRangeLabel,
        query,
        status,
        uploading,
        savingImport,
        upload,
        manualTransaction,
        importPreview,
        newCategory,
        transactionKinds,
        account,
        balance,
        accountEdit,
        income,
        payrollDeduction,
        savingsInvestment,
        lastImportMessage,
        filteredTransactions,
        knownCategories,
        invalidImportPreviewRows,
        importPreviewDebits,
        importPreviewCredits,
        importPreviewByCategory,
        monthlyMax,
        rangedMonthlyCashFlow,
        rangedSpendingByCategory,
        spendingTrend,
        spendingTrendClass,
        savingsRateText,
        savingsRateClass,
        netWorthGrowth,
        growthClass,
        chartSeries,
        chartDots,
        chartDateLabels,
        chartValueLabels,
        categorySpendingTotal,
        selectFile,
        uploadCsv,
        saveImportPreview,
        discardImportPreview,
        removePreviewTransaction,
        saveManualTransaction,
        deleteTransaction,
        clearTransactions,
        recategorizeTransaction,
        chooseTransactionCategory,
        saveNewCategory,
        choosePreviewCategory,
        savePreviewNewCategory,
        cancelNewCategory,
        isAddingCategory,
        categorySelectValue,
        categoryOptionKey,
        categorySelectLabel,
        categorySelectTitle,
        newCategoryInputTitle,
        newCategoryPlaceholder,
        saveCategoryRuleForTransaction,
        deleteCategoryRule,
        saveIncome,
        deleteIncome,
        savePayrollDeduction,
        deletePayrollDeduction,
        saveSavingsInvestment,
        deleteSavingsInvestment,
        saveGoal,
        deleteGoal,
        addGoalContribution,
        deleteGoalContribution,
        saveGoalMilestone,
        deleteGoalMilestone,
        saveAccount,
        openPlaidLink,
        syncPlaidItem,
        syncAllPlaidItems,
        disconnectPlaidItem,
        plaidTimeLabel,
        saveAccountSnapshot,
        editAccount,
        cancelAccountEdit,
        isEditingAccount,
        saveAccountEdit,
        deleteAccount,
        refresh,
        money,
        percent,
        dateLabel,
        barHeight,
        amountClass,
        matchTargetLabel
    };
};
