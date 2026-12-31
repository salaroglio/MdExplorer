/**
 * Documento di verifica: i pulsanti «Verifica» e «Conferma» delle regole (```lean-regola).
 * L'HTML lo scrive sempre il servizio (VerificationView): qui si chiede e si sostituisce. I testi arrivano da lì.
 */
(function () {
    'use strict';

    function post(url, body) {
        return fetch(url, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body || {}) })
            .then(function (response) {
                return response.json().catch(function () { return {}; }).then(function (answer) {
                    if (response.ok) return answer;
                    var error = new Error(answer.error || answer.title || ('HTTP ' + response.status));
                    error.answer = answer;
                    throw error;
                });
            });
    }

    function documentRequest(more) {
        return Object.assign({
            projectPath: document.body.getAttribute('ProjectPath'),
            path: document.body.getAttribute('DocumentPath')
        }, more);
    }

    function show(page) {
        var bars = document.querySelectorAll('.mde-verify-bar'), rows = document.querySelectorAll('.mde-verify-rule');
        // Il documento è cambiato da quando la pagina è stata disegnata: a pezzi non tornerebbe più.
        if (bars.length !== page.bars.length || rows.length !== page.rows.length) { window.location.reload(); return; }
        bars.forEach(function (bar, i) { bar.outerHTML = page.bars[i]; });
        rows.forEach(function (row, i) { row.outerHTML = page.rows[i]; });
    }

    function say(section, text, action) {
        var bar = document.querySelector('.mde-verify-bar[data-section="' + section + '"]');
        var box = bar && bar.querySelector('.mde-verify-message');
        if (!box) return;
        box.textContent = text;
        if (action) { box.appendChild(document.createTextNode(' ')); box.appendChild(action); }
        box.hidden = !text;
        if (text) box.scrollIntoView({ block: 'nearest' });
    }

    function busy(on) {
        document.querySelectorAll('.mde-verify-run, .mde-verify-confirm').forEach(function (b) { b.disabled = on; });
    }

    function verify(section) {
        busy(true);
        var button = document.querySelector('.mde-verify-bar[data-section="' + section + '"] .mde-verify-run');
        var label = button && button.textContent;
        if (button) button.textContent = button.dataset.busy;
        say(section, '');
        return post('/api/process-verification/verify', documentRequest()).then(show, function (error) {
            busy(false);
            if (button) button.textContent = label;
            say(section, error.message, error.answer && error.answer.missingLean ? downloadButton(section, error.answer) : null);
        });
    }

    function downloadButton(section, answer) {
        var button = document.createElement('button');
        button.type = 'button';
        button.className = 'mde-verify-download';
        button.textContent = answer.download;
        button.addEventListener('click', function () {
            busy(true);
            say(section, answer.downloading);
            post('/api/A2A/workflow/round-tool/download').then(function () { return verify(section); }, function (error) {
                busy(false);
                say(section, error.message, button);
            });
        });
        return button;
    }

    document.addEventListener('click', function (event) {
        var run = event.target.closest('.mde-verify-run');
        if (run) { event.preventDefault(); verify(run.closest('.mde-verify-bar').dataset.section); return; }

        var confirm = event.target.closest('.mde-verify-confirm');
        if (!confirm) return;
        event.preventDefault();
        var row = confirm.closest('.mde-verify-rule');
        busy(true);
        post('/api/process-verification/confirm', documentRequest({ confirmation: confirm.dataset.confirmation, confirmed: confirm.dataset.done !== '1' }))
            .then(show, function (error) {
                busy(false);
                var note = row.querySelector('.mde-verify-failed') || confirm.parentElement.appendChild(document.createElement('div'));
                note.className = 'mde-verify-failed';
                note.textContent = error.message;
            });
    });
})();
