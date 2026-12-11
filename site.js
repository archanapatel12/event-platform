// Small helpers used across the organizer app.
document.addEventListener('DOMContentLoaded', function () {
    // Confirm before destructive actions: <form data-confirm="Delete this?">
    document.querySelectorAll('form[data-confirm]').forEach(function (form) {
        form.addEventListener('submit', function (e) {
            if (!window.confirm(form.getAttribute('data-confirm'))) e.preventDefault();
        });
    });

    // Prevent double submits and show a loading state: <button data-loading-text="Saving...">
    document.querySelectorAll('form').forEach(function (form) {
        form.addEventListener('submit', function () {
            if (form.hasAttribute('data-confirm')) return;
            window.setTimeout(function () {
                form.querySelectorAll('button[type=submit][data-loading-text]').forEach(function (btn) {
                    if (form.checkValidity && !form.checkValidity()) return;
                    btn.disabled = true;
                    btn.textContent = btn.getAttribute('data-loading-text');
                });
            }, 0);
        });
    });

    // Copy-to-clipboard buttons: <button data-copy="text">
    document.querySelectorAll('[data-copy]').forEach(function (btn) {
        btn.addEventListener('click', function () {
            var text = btn.getAttribute('data-copy');
            var done = function () {
                var old = btn.textContent;
                btn.textContent = 'Copied';
                window.setTimeout(function () { btn.textContent = old; }, 1500);
            };
            if (navigator.clipboard) { navigator.clipboard.writeText(text).then(done); }
            else { var t = document.createElement('textarea'); t.value = text; document.body.appendChild(t); t.select(); document.execCommand('copy'); document.body.removeChild(t); done(); }
        });
    });

    // Keep a colour picker and its hex text box in sync
    document.querySelectorAll('input[type=color][data-sync]').forEach(function (picker) {
        var text = document.getElementById(picker.getAttribute('data-sync'));
        if (!text) return;
        picker.addEventListener('input', function () { text.value = picker.value.toUpperCase(); });
        text.addEventListener('input', function () { if (/^#[0-9a-fA-F]{6}$/.test(text.value)) picker.value = text.value; });
    });
});
