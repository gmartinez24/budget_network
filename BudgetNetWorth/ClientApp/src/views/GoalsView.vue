<script setup>
import { computed, reactive, ref } from 'vue';
import { useFinanceWorkspaceContext } from '../composables/useFinanceWorkspace';
import { today } from '../utils/formatters';

const {
    goals,
    overview,
    money,
    percent,
    dateLabel,
    saveGoal,
    deleteGoal,
    addGoalContribution,
    deleteGoalContribution,
    saveGoalMilestone,
    deleteGoalMilestone
} = useFinanceWorkspaceContext();

const blankGoal = () => ({
    name: '',
    targetAmount: 0,
    targetDate: '',
    notes: '',
    linkedAccountIds: []
});

const newGoal = reactive(blankGoal());
const editGoal = reactive({ id: '', ...blankGoal() });
const expandedGoalId = ref('');
const contributionForms = reactive({});
const milestoneForms = reactive({});
const milestoneEdit = reactive({ goalId: '', id: '', name: '', targetAmount: 0 });

const assetAccounts = computed(() => overview.value.accounts
    .filter(account => account.type !== 'Liability'));

const goalProgress = (goal) => {
    const linked = assetAccounts.value
        .filter(account => goal.linkedAccountIds?.includes(account.id))
        .reduce((total, account) => total + Number(account.currentBalance), 0);
    const manual = (goal.contributions ?? [])
        .reduce((total, contribution) => total + Number(contribution.amount), 0);
    const total = linked + manual;
    const ratio = Number(goal.targetAmount) > 0 ? total / Number(goal.targetAmount) : 0;
    return { linked, manual, total, ratio, cappedRatio: Math.min(Math.max(ratio, 0), 1) };
};

const totalTarget = computed(() => goals.value
    .reduce((total, goal) => total + Number(goal.targetAmount), 0));
const totalProgress = computed(() => goals.value
    .reduce((total, goal) => total + goalProgress(goal).total, 0));
const completedGoals = computed(() => goals.value
    .filter(goal => goalProgress(goal).ratio >= 1).length);

const accountName = (accountId) => assetAccounts.value
    .find(account => account.id === accountId)?.name ?? 'Unavailable account';

const sourceLabel = (goal) => {
    const accountCount = goal.linkedAccountIds?.length ?? 0;
    const manualCount = goal.contributions?.length ?? 0;
    if (accountCount && manualCount) return `${accountCount} account${accountCount === 1 ? '' : 's'} + manual deposits`;
    if (accountCount) return `${accountCount} linked account${accountCount === 1 ? '' : 's'}`;
    if (manualCount) return 'Manual deposits';
    return 'No funding source yet';
};

const dueLabel = (goal) => {
    if (!goal.targetDate) return 'No target date';
    const target = new Date(`${goal.targetDate}T12:00:00`);
    const days = Math.ceil((target - new Date()) / 86400000);
    if (days < 0) return `${Math.abs(days)} days past target`;
    if (days === 0) return 'Target is today';
    return `${days} day${days === 1 ? '' : 's'} remaining`;
};

const toggleAccount = (form, accountId) => {
    const index = form.linkedAccountIds.indexOf(accountId);
    if (index >= 0) form.linkedAccountIds.splice(index, 1);
    else form.linkedAccountIds.push(accountId);
};

const createGoal = async () => {
    if (await saveGoal(newGoal)) Object.assign(newGoal, blankGoal());
};

const startEdit = (goal) => {
    Object.assign(editGoal, {
        id: goal.id,
        name: goal.name,
        targetAmount: Number(goal.targetAmount),
        targetDate: goal.targetDate ?? '',
        notes: goal.notes ?? '',
        linkedAccountIds: [...(goal.linkedAccountIds ?? [])]
    });
    expandedGoalId.value = goal.id;
};

const finishEdit = async () => {
    if (await saveGoal(editGoal, editGoal.id)) editGoal.id = '';
};

const contributionForm = (goalId) => {
    contributionForms[goalId] ??= { date: today(), amount: 0, note: '' };
    return contributionForms[goalId];
};

const milestoneForm = (goalId) => {
    milestoneForms[goalId] ??= { name: '', targetAmount: 0 };
    return milestoneForms[goalId];
};

const contribute = async (goalId) => {
    const form = contributionForm(goalId);
    if (await addGoalContribution(goalId, form)) {
        form.amount = 0;
        form.note = '';
    }
};

const addMilestone = async (goalId) => {
    const form = milestoneForm(goalId);
    if (await saveGoalMilestone(goalId, form)) {
        form.name = '';
        form.targetAmount = 0;
    }
};

const startMilestoneEdit = (goalId, milestone) => Object.assign(milestoneEdit, {
    goalId,
    id: milestone.id,
    name: milestone.name,
    targetAmount: Number(milestone.targetAmount)
});

const finishMilestoneEdit = async () => {
    if (await saveGoalMilestone(milestoneEdit.goalId, milestoneEdit, milestoneEdit.id)) {
        milestoneEdit.id = '';
        milestoneEdit.goalId = '';
    }
};
</script>

<template>
    <section class="goals-page">
        <div class="goal-summary-grid">
            <article class="goal-summary-card goal-summary-primary">
                <span>Total saved toward goals</span>
                <strong>{{ money(totalProgress) }}</strong>
                <small>{{ percent(totalTarget ? totalProgress / totalTarget : 0) }} of {{ money(totalTarget) }}</small>
            </article>
            <article class="goal-summary-card">
                <span>Active goals</span>
                <strong>{{ goals.length }}</strong>
                <small>{{ completedGoals }} completed</small>
            </article>
            <article class="goal-summary-card">
                <span>Linked cash</span>
                <strong>{{ money(goals.reduce((sum, goal) => sum + goalProgress(goal).linked, 0)) }}</strong>
                <small>Latest linked account balances</small>
            </article>
        </div>

        <article class="panel goal-create-panel">
            <div class="panel-heading">
                <div>
                    <h2>Create a savings goal</h2>
                    <p>Track account balances, manual deposits, or both.</p>
                </div>
            </div>
            <form class="goal-form" @submit.prevent="createGoal">
                <label>
                    Goal name
                    <input v-model="newGoal.name" type="text" placeholder="Emergency fund, vacation, new car" required>
                </label>
                <label>
                    Target amount
                    <input v-model.number="newGoal.targetAmount" type="number" min="0.01" step="0.01" required>
                </label>
                <label>
                    Target date <small>Optional</small>
                    <input v-model="newGoal.targetDate" type="date">
                </label>
                <label class="goal-notes-field">
                    Notes <small>Optional</small>
                    <input v-model="newGoal.notes" type="text" placeholder="What this goal will make possible">
                </label>
                <fieldset class="goal-account-picker">
                    <legend>Link accounts <small>Optional</small></legend>
                    <p v-if="!assetAccounts.length">Add an asset account first, or fund this goal manually after creating it.</p>
                    <label v-for="account in assetAccounts" :key="account.id" class="goal-account-option">
                        <input
                            type="checkbox"
                            :checked="newGoal.linkedAccountIds.includes(account.id)"
                            @change="toggleAccount(newGoal, account.id)"
                        >
                        <span><strong>{{ account.name }}</strong><small>{{ account.classification }} · {{ money(account.currentBalance) }}</small></span>
                    </label>
                </fieldset>
                <button class="primary-button" type="submit">Create Goal</button>
            </form>
        </article>

        <div v-if="goals.length" class="goal-grid">
            <article v-for="goal in goals" :key="goal.id" class="panel goal-card" :class="{ complete: goalProgress(goal).ratio >= 1 }">
                <template v-if="editGoal.id !== goal.id">
                    <header class="goal-card-heading">
                        <div class="goal-symbol" aria-hidden="true">
                            <svg viewBox="0 0 24 24"><circle cx="12" cy="12" r="8"/><circle cx="12" cy="12" r="3"/><path d="m15 9 5-5m0 0v4m0-4h-4"/></svg>
                        </div>
                        <div>
                            <span class="goal-state">{{ goalProgress(goal).ratio >= 1 ? 'Goal reached' : 'Savings goal' }}</span>
                            <h2>{{ goal.name }}</h2>
                            <p>{{ sourceLabel(goal) }}</p>
                        </div>
                        <div class="goal-card-actions">
                            <button class="text-button rule-button" type="button" @click="startEdit(goal)">Edit</button>
                            <button class="text-button" type="button" @click="deleteGoal(goal)">Delete</button>
                        </div>
                    </header>

                    <div class="goal-amount-row">
                        <div><strong>{{ money(goalProgress(goal).total) }}</strong><span>of {{ money(goal.targetAmount) }}</span></div>
                        <strong>{{ percent(goalProgress(goal).cappedRatio) }}</strong>
                    </div>
                    <div class="goal-progress" role="progressbar" :aria-valuenow="Math.round(goalProgress(goal).cappedRatio * 100)" aria-valuemin="0" aria-valuemax="100">
                        <span :style="{ width: `${goalProgress(goal).cappedRatio * 100}%` }"></span>
                    </div>
                    <div class="goal-meta-row">
                        <span>{{ goal.targetDate ? dateLabel(goal.targetDate) : 'Flexible timeline' }}</span>
                        <span>{{ dueLabel(goal) }}</span>
                        <span>{{ money(Math.max(Number(goal.targetAmount) - goalProgress(goal).total, 0)) }} to go</span>
                    </div>
                    <p v-if="goal.notes" class="goal-notes">{{ goal.notes }}</p>

                    <div v-if="goal.milestones?.length" class="goal-milestone-strip">
                        <div
                            v-for="milestone in goal.milestones"
                            :key="milestone.id"
                            :class="{ reached: goalProgress(goal).total >= Number(milestone.targetAmount) }"
                        >
                            <i></i><span>{{ milestone.name }}</span><small>{{ money(milestone.targetAmount) }}</small>
                        </div>
                    </div>

                    <button class="goal-details-toggle" type="button" @click="expandedGoalId = expandedGoalId === goal.id ? '' : goal.id">
                        {{ expandedGoalId === goal.id ? 'Close goal details' : 'Manage funding & milestones' }}
                    </button>

                    <div v-if="expandedGoalId === goal.id" class="goal-details">
                        <section>
                            <h3>Add money manually</h3>
                            <form class="goal-contribution-form" @submit.prevent="contribute(goal.id)">
                                <label>Date<input v-model="contributionForm(goal.id).date" type="date"></label>
                                <label>Amount<input v-model.number="contributionForm(goal.id).amount" type="number" min="0.01" step="0.01"></label>
                                <label>Note<input v-model="contributionForm(goal.id).note" type="text" placeholder="Optional deposit note"></label>
                                <button class="secondary-button" type="submit">Add Money</button>
                            </form>
                            <div v-if="goal.contributions?.length" class="goal-history">
                                <div v-for="contribution in goal.contributions" :key="contribution.id">
                                    <span><strong>{{ money(contribution.amount) }}</strong><small>{{ dateLabel(contribution.date) }}{{ contribution.note ? ` · ${contribution.note}` : '' }}</small></span>
                                    <button class="text-button" type="button" @click="deleteGoalContribution(goal.id, contribution)">Remove</button>
                                </div>
                            </div>
                        </section>

                        <section>
                            <h3>Milestones</h3>
                            <form class="goal-milestone-form" @submit.prevent="addMilestone(goal.id)">
                                <label>Name<input v-model="milestoneForm(goal.id).name" type="text" placeholder="First $1,000"></label>
                                <label>Amount<input v-model.number="milestoneForm(goal.id).targetAmount" type="number" min="0.01" step="0.01"></label>
                                <button class="secondary-button" type="submit">Add Milestone</button>
                            </form>
                            <div v-if="goal.milestones?.length" class="goal-history milestone-history">
                                <div v-for="milestone in goal.milestones" :key="milestone.id">
                                    <form v-if="milestoneEdit.id === milestone.id" class="milestone-edit-form" @submit.prevent="finishMilestoneEdit">
                                        <input v-model="milestoneEdit.name" type="text">
                                        <input v-model.number="milestoneEdit.targetAmount" type="number" min="0.01" step="0.01">
                                        <button class="text-button rule-button" type="submit">Save</button>
                                        <button class="text-button" type="button" @click="milestoneEdit.id = ''">Cancel</button>
                                    </form>
                                    <template v-else>
                                        <span><strong>{{ milestone.name }}</strong><small>{{ money(milestone.targetAmount) }}</small></span>
                                        <span class="goal-history-actions">
                                            <button class="text-button rule-button" type="button" @click="startMilestoneEdit(goal.id, milestone)">Edit</button>
                                            <button class="text-button" type="button" @click="deleteGoalMilestone(goal.id, milestone)">Delete</button>
                                        </span>
                                    </template>
                                </div>
                            </div>
                        </section>
                    </div>
                </template>

                <form v-else class="goal-edit-form" @submit.prevent="finishEdit">
                    <div class="panel-heading"><div><h2>Edit goal</h2><p>Update the target, timeline, or tracked accounts.</p></div></div>
                    <div class="goal-edit-fields">
                        <label>Name<input v-model="editGoal.name" type="text" required></label>
                        <label>Target<input v-model.number="editGoal.targetAmount" type="number" min="0.01" step="0.01" required></label>
                        <label>Target date<input v-model="editGoal.targetDate" type="date"></label>
                        <label>Notes<input v-model="editGoal.notes" type="text"></label>
                    </div>
                    <fieldset class="goal-account-picker compact">
                        <legend>Linked accounts</legend>
                        <label v-for="account in assetAccounts" :key="account.id" class="goal-account-option">
                            <input type="checkbox" :checked="editGoal.linkedAccountIds.includes(account.id)" @change="toggleAccount(editGoal, account.id)">
                            <span><strong>{{ account.name }}</strong><small>{{ money(account.currentBalance) }}</small></span>
                        </label>
                    </fieldset>
                    <div class="form-actions">
                        <button class="primary-button" type="submit">Save Changes</button>
                        <button class="secondary-button" type="button" @click="editGoal.id = ''">Cancel</button>
                    </div>
                </form>
            </article>
        </div>

        <article v-else class="panel goal-empty">
            <div class="goal-symbol" aria-hidden="true"><svg viewBox="0 0 24 24"><circle cx="12" cy="12" r="8"/><circle cx="12" cy="12" r="3"/></svg></div>
            <h2>Your next milestone starts here</h2>
            <p>Create a goal above, then link an account or add deposits manually as you save.</p>
        </article>
    </section>
</template>
