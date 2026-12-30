document.addEventListener('DOMContentLoaded', function () {
    // 1. Show / Hide password buttons
    document.querySelectorAll('[data-toggle-password]').forEach(function (btn) {
        btn.addEventListener('click', function () {
            var group = btn.closest('.ns-input-group');
            var targetId = btn.getAttribute('data-toggle-password');
            var input = (group && group.querySelector('input'))
                || (targetId ? document.getElementById(targetId) : null);

            if (!(input instanceof HTMLInputElement)) return;

            var show = input.type === 'password';
            input.type = show ? 'text' : 'password';
            btn.setAttribute('aria-pressed', String(show));
            btn.setAttribute('aria-label', show ? 'Hide password' : 'Show password');
            btn.textContent = show ? 'Hide' : 'Show';
        });
    });

    // 2. Enable/disable Create Account button based on Terms checkbox (Register only)
    var terms = document.getElementById('acceptTerms')
        || document.querySelector('input[type="checkbox"][name="AcceptTerms"]');
    var submitBtn = document.getElementById('createAccountBtn')
        || document.querySelector('.ns-auth-form button[type="submit"]');

    if (terms instanceof HTMLInputElement && submitBtn instanceof HTMLButtonElement) {
        var syncSubmit = function () {
            submitBtn.disabled = !terms.checked;
        };
        terms.addEventListener('change', syncSubmit);
        syncSubmit();
    }

    // 3. Live password complexity hint (Register & Change Password)
    var hintPairs = [
        { inputId: 'regPassword', hintId: 'regPasswordHint' },
        { inputId: 'newPassword', hintId: 'newPasswordHint' }
    ];

    hintPairs.forEach(function (pair) {
        var pwd = document.getElementById(pair.inputId);
        var hint = document.getElementById(pair.hintId);
        if (!(pwd instanceof HTMLInputElement) || !(hint instanceof HTMLElement)) return;

        var hasTyped = false;
        var checkHint = function () {
            var v = pwd.value;
            if (!hasTyped || v.length === 0) {
                hint.style.display = 'none';
                hint.textContent = '';
                return;
            }

            var strong = v.length >= 12
                && /[A-Z]/.test(v)
                && /[a-z]/.test(v)
                && /[0-9]/.test(v)
                && /[^A-Za-z0-9]/.test(v);

            hint.textContent = strong
                ? ''
                : 'Password must be at least 12 characters with uppercase, lowercase, number, and symbol.';
            hint.style.display = strong ? 'none' : 'block';
        };

        pwd.addEventListener('input', function () {
            hasTyped = true;
            checkHint();
        });
        pwd.addEventListener('blur', function () {
            if (pwd.value.length > 0) {
                hasTyped = true;
                checkHint();
            }
        });
    });
});