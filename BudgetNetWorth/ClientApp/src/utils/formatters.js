const currency = new Intl.NumberFormat('en-US', {
    style: 'currency',
    currency: 'USD'
});

const percentFormat = new Intl.NumberFormat('en-US', {
    style: 'percent',
    maximumFractionDigits: 1
});

export const today = () => new Date().toISOString().slice(0, 10);

export const money = (value) => currency.format(Number(value ?? 0));

export const percent = (value) => percentFormat.format(Number(value ?? 0));

export const dateLabel = (value) => new Date(`${value}T12:00:00`).toLocaleDateString('en-US', {
    month: 'short',
    day: 'numeric',
    year: 'numeric'
});
