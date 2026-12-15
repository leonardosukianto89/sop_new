const refundForm = document.getElementById("supplier-refund-form");
const refundQuantity = refundForm.elements.namedItem("Input.Quantity");
const refundPrice = refundForm.elements.namedItem("Input.NewUnitPrice");
const refundTotal = document.getElementById("supplier-refund-total");
const refundDigits = Number(refundForm.dataset.currencyDigits);
const refundFormat = new Intl.NumberFormat(document.documentElement.lang || undefined, {
    minimumFractionDigits: refundDigits,
    maximumFractionDigits: refundDigits
});

function updateRefundTotal() {
    const difference = Number(refundForm.dataset.originalPrice) - refundPrice.valueAsNumber;
    refundTotal.value = difference > 0 && refundQuantity.valueAsNumber > 0
        ? refundForm.dataset.currency + " " + refundFormat.format(refundQuantity.valueAsNumber * difference)
        : "—";
}

refundForm.addEventListener("input", updateRefundTotal);
updateRefundTotal();
