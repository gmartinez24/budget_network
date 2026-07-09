<script setup>
import { useFinanceWorkspaceContext } from '../composables/useFinanceWorkspace';

const props = defineProps({
    transaction: {
        type: Object,
        required: true
    },
    preview: {
        type: Boolean,
        default: false
    }
});

const workspace = useFinanceWorkspaceContext();
const {
    knownCategories,
    newCategory,
    cancelNewCategory,
    isAddingCategory,
    categorySelectValue,
    categoryOptionKey,
    categorySelectLabel,
    categorySelectTitle,
    newCategoryInputTitle,
    newCategoryPlaceholder
} = workspace;

const chooseCategory = (event) => {
    const category = event.target.value;
    return props.preview
        ? workspace.choosePreviewCategory(props.transaction, category)
        : workspace.chooseTransactionCategory(props.transaction, category);
};

const saveCategory = () => {
    return props.preview
        ? workspace.savePreviewNewCategory(props.transaction)
        : workspace.saveNewCategory(props.transaction);
};
</script>

<template>
    <div class="category-editor">
        <select
            class="category-edit"
            :value="categorySelectValue(transaction)"
            :title="categorySelectTitle(transaction)"
            @change="chooseCategory">
            <option disabled value="">{{ categorySelectLabel(transaction) }}</option>
            <option v-for="category in knownCategories" :key="categoryOptionKey(transaction, category)" :value="category">{{ category }}</option>
            <option value="__new__">New category...</option>
        </select>
        <div v-if="isAddingCategory(transaction)" class="new-category-row">
            <input
                v-model="newCategory.value"
                class="new-category-input"
                type="text"
                :placeholder="newCategoryPlaceholder(transaction)"
                :title="newCategoryInputTitle(transaction)"
                @keydown.enter.prevent="saveCategory"
                @keydown.escape.prevent="cancelNewCategory">
            <button class="text-button rule-button" type="button" @click="saveCategory">Add</button>
            <button class="text-button" type="button" @click="cancelNewCategory">Cancel</button>
        </div>
    </div>
</template>
