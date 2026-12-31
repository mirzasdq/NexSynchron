/* ==========================================================================
   NexScholar Event Form: Dynamic Tentative Schedule Builder & Format Hints
   Zero inline scripts (strict-CSP safe).
   ========================================================================== */
(function () {
    'use strict';

    function reindexSlots(container) {
        var rows = container.querySelectorAll('[data-tentative-row]');
        rows.forEach(function (row, idx) {
            var timeInput = row.querySelector('.nxs-tentative-time-input');
            var actInput = row.querySelector('.nxs-tentative-act-input');
            if (timeInput) timeInput.name = 'TentativeSlots[' + idx + '].TimeRange';
            if (actInput) actInput.name = 'TentativeSlots[' + idx + '].Activity';
        });
    }

    function createSlotRow(index) {
        var row = document.createElement('div');
        row.className = 'nxs-tentative-row';
        row.setAttribute('data-tentative-row', '');

        var timeInput = document.createElement('input');
        timeInput.type = 'text';
        timeInput.name = 'TentativeSlots[' + index + '].TimeRange';
        timeInput.className = 'nxs-input nxs-tentative-time-input';
        timeInput.placeholder = '09:00 AM - 10:30 AM';
        timeInput.setAttribute('aria-label', 'Slot time range');

        var actInput = document.createElement('input');
        actInput.type = 'text';
        actInput.name = 'TentativeSlots[' + index + '].Activity';
        actInput.className = 'nxs-input nxs-tentative-act-input';
        actInput.placeholder = 'Activity / session title';
        actInput.setAttribute('aria-label', 'Slot activity');

        var removeBtn = document.createElement('button');
        removeBtn.type = 'button';
        removeBtn.className = 'nxs-btn nxs-btn-soft nxs-btn-sm';
        removeBtn.setAttribute('data-remove-slot', '');
        removeBtn.setAttribute('aria-label', 'Remove slot');
        removeBtn.textContent = 'Remove';

        row.appendChild(timeInput);
        row.appendChild(actInput);
        row.appendChild(removeBtn);
        return row;
    }

    function boot() {
        var form = document.querySelector('[data-event-form]');
        if (!form) return;

        var list = form.querySelector('[data-tentative-list]');
        var addBtn = form.querySelector('[data-add-slot]');
        var formatSelect = form.querySelector('[data-format-select]');
        var venueInput = form.querySelector('[data-venue-input]');

        if (addBtn && list) {
            addBtn.addEventListener('click', function () {
                var count = list.querySelectorAll('[data-tentative-row]').length;
                var newRow = createSlotRow(count);
                list.appendChild(newRow);
                var firstInput = newRow.querySelector('input');
                if (firstInput) firstInput.focus();
            });

            list.addEventListener('click', function (event) {
                var btn = event.target.closest('[data-remove-slot]');
                if (!btn) return;
                var row = btn.closest('[data-tentative-row]');
                if (row) {
                    row.remove();
                    reindexSlots(list);
                }
            });
        }

        if (formatSelect && venueInput) {
            function syncVenuePlaceholder() {
                if (formatSelect.value === 'Online') {
                    venueInput.placeholder = 'e.g., https://zoom.us/j/... or Online';
                } else {
                    venueInput.placeholder = 'e.g., Dewan Seminar N28, UTM Skudai';
                }
            }

            formatSelect.addEventListener('change', syncVenuePlaceholder);
            syncVenuePlaceholder();
        }
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', boot);
    } else {
        boot();
    }
})();
