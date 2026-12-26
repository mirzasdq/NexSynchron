/* ==========================================================================
   NexScholar Mobile-Compatible QR Attendance Scanner
   Zero inline scripts (strict-CSP safe). Supports scanning both outside event
   blocks (updates event cards live) and inside an event block (moves attendees
   from Pending below the divider to Checked In above with check-in time).
   ========================================================================== */
(function () {
    'use strict';

    function initAttendanceScanner(root) {
        var video = root.querySelector('#qr-video');
        var idleBox = root.querySelector('[data-qr-idle]');
        var toggleBtn = root.querySelector('[data-qr-toggle]');
        var toggleLabel = root.querySelector('[data-qr-toggle-label]');
        var cameraStatus = root.querySelector('[data-qr-camera-status]');
        var form = root.querySelector('[data-qr-form]');
        var codeInput = root.querySelector('[data-qr-code-input]');
        var eventIdInput = root.querySelector('[data-qr-event-id]');
        var feedbackBox = root.querySelector('[data-qr-feedback]');
        var quickFillButtons = root.querySelectorAll('[data-quick-code]');
        var eventSearchInput = root.querySelector('[data-event-block-search]');
        var eventCards = root.querySelectorAll('[data-event-card-id]');
        var eventEmptyBox = root.querySelector('[data-event-blocks-empty]');

        // Inside-event roster elements
        var checkedInList = root.querySelector('[data-checkedin-list]');
        var pendingList = root.querySelector('[data-pending-list]');
        var checkedInCountEl = root.querySelector('[data-checkedin-count]');
        var checkedInPillEl = root.querySelector('[data-checkedin-pill]');
        var pendingCountEl = root.querySelector('[data-pending-count]');
        var rosterSummaryEl = root.querySelector('[data-roster-summary]');

        var stream = null;
        var scanning = false;
        var rafId = null;
        var canvas = document.createElement('canvas');
        var ctx = canvas.getContext('2d', { willReadFrequently: true });
        var lastScannedCode = '';
        var lastScanTime = 0;
        var isSubmitting = false;

        var nativeDetector = null;
        if ('BarcodeDetector' in window) {
            try {
                nativeDetector = new window.BarcodeDetector({ formats: ['qr_code'] });
            } catch (err) {
                nativeDetector = null;
            }
        }

        function setFeedback(success, message) {
            if (!feedbackBox) return;
            feedbackBox.classList.remove('nxs-is-hidden', 'nxs-alert-success', 'nxs-alert-error');
            feedbackBox.classList.add(success ? 'nxs-alert-success' : 'nxs-alert-error');
            feedbackBox.textContent = message;
        }

        function setCameraStatus(text) {
            if (cameraStatus) {
                cameraStatus.textContent = text;
            }
        }

        function buildCheckedInRow(record) {
            var row = document.createElement('div');
            row.className = 'nxs-attendee-row is-checkedin';
            row.setAttribute('data-booking-ref', record.bookingReference);

            var main = document.createElement('div');
            main.className = 'nxs-attendee-main';

            var avatar = document.createElement('span');
            avatar.className = 'nxs-attendee-avatar is-checkedin';
            avatar.setAttribute('aria-hidden', 'true');
            avatar.textContent = record.initials || 'NS';

            var textWrap = document.createElement('div');
            var nameEl = document.createElement('div');
            nameEl.className = 'nxs-attendee-name';
            nameEl.textContent = record.participantName;

            var refEl = document.createElement('div');
            refEl.className = 'nxs-attendee-ref';
            refEl.textContent = record.bookingReference;

            textWrap.appendChild(nameEl);
            textWrap.appendChild(refEl);
            main.appendChild(avatar);
            main.appendChild(textWrap);

            var meta = document.createElement('div');
            meta.className = 'nxs-attendee-meta';

            var pill = document.createElement('span');
            pill.className = 'nxs-status-pill tone-available';
            var dot = document.createElement('span');
            dot.className = 'nxs-status-dot';
            dot.setAttribute('aria-hidden', 'true');
            pill.appendChild(dot);
            pill.appendChild(document.createTextNode(' Checked In'));

            var timeEl = document.createElement('span');
            timeEl.className = 'nxs-attendee-time';
            timeEl.textContent = record.checkedInTimeLabel;

            meta.appendChild(pill);
            meta.appendChild(timeEl);

            row.appendChild(main);
            row.appendChild(meta);
            return row;
        }

        function syncRosterCounts() {
            if (!checkedInList || !pendingList) return;

            var checkedInRows = checkedInList.querySelectorAll('[data-booking-ref]').length;
            var pendingRows = pendingList.querySelectorAll('[data-booking-ref]').length;
            var total = checkedInRows + pendingRows;

            if (checkedInCountEl) checkedInCountEl.textContent = String(checkedInRows);
            if (checkedInPillEl) checkedInPillEl.textContent = checkedInRows + ' Checked In';
            if (pendingCountEl) pendingCountEl.textContent = String(pendingRows);
            if (rosterSummaryEl) rosterSummaryEl.textContent = checkedInRows + ' of ' + total + ' checked in';

            if (pendingRows === 0 && !pendingList.querySelector('[data-pending-empty]')) {
                var empty = document.createElement('div');
                empty.className = 'nxs-roster-empty';
                empty.setAttribute('data-pending-empty', '');
                empty.textContent = 'All confirmed participants have checked in!';
                pendingList.appendChild(empty);
            }
        }

        function updateUiAfterCheckIn(record) {
            if (!record) return;

            // 1. Inside an event block: move from Pending to Checked In (top section)
            if (checkedInList && pendingList) {
                var escapedRef = CSS.escape(record.bookingReference);
                var alreadyCheckedIn = checkedInList.querySelector('[data-booking-ref="' + escapedRef + '"]');
                if (!alreadyCheckedIn) {
                    var pendingEmpty = pendingList.querySelector('[data-pending-empty]');
                    if (pendingEmpty) pendingEmpty.remove();

                    var pendingRow = pendingList.querySelector('[data-booking-ref="' + escapedRef + '"]');
                    if (pendingRow) {
                        pendingRow.remove();
                    }

                    var checkedInEmpty = checkedInList.querySelector('[data-checkedin-empty]');
                    if (checkedInEmpty) checkedInEmpty.remove();

                    checkedInList.insertBefore(buildCheckedInRow(record), checkedInList.firstChild);
                    syncRosterCounts();
                }
            }

            // 2. Outside event blocks: update the matching event block's checked-in meter
            if (record.eventId) {
                var card = root.querySelector('[data-event-card-id="' + record.eventId + '"]');
                if (card) {
                    var current = parseInt(card.getAttribute('data-checkedin-count') || '0', 10);
                    var expected = parseInt(card.getAttribute('data-expected-count') || '0', 10);
                    var next = current + 1;
                    if (expected > 0 && next > expected) next = expected;

                    card.setAttribute('data-checkedin-count', String(next));
                    var ratioEl = card.querySelector('[data-card-ratio]');
                    if (ratioEl) ratioEl.textContent = next + '/' + expected + ' attendees';

                    var progEl = card.querySelector('[data-card-progress]');
                    if (progEl) progEl.value = next;
                }
            }
        }

        async function submitCheckIn(code) {
            var trimmed = (code || '').trim();
            if (!trimmed || isSubmitting) return;

            isSubmitting = true;
            try {
                var tokenInput = form.querySelector('input[name="__RequestVerificationToken"]');
                var body = new FormData();
                body.append('checkInCode', trimmed);
                if (eventIdInput && eventIdInput.value) {
                    body.append('eventId', eventIdInput.value);
                }
                if (tokenInput) {
                    body.append('__RequestVerificationToken', tokenInput.value);
                }

                var response = await fetch(form.getAttribute('action') || '/MyEvents/RecordAttendance', {
                    method: 'POST',
                    body: body,
                    headers: { 'X-Requested-With': 'XMLHttpRequest' }
                });

                var data = await response.json();
                setFeedback(Boolean(data.success), data.message || 'Request processed.');
                if (data.success && data.record) {
                    updateUiAfterCheckIn(data.record);
                    if (codeInput) codeInput.value = '';
                }
            } catch (err) {
                setFeedback(false, 'Unable to reach server. Please try again.');
            } finally {
                isSubmitting = false;
            }
        }

        function stopCamera() {
            scanning = false;
            if (rafId !== null) {
                window.cancelAnimationFrame(rafId);
                rafId = null;
            }
            if (stream) {
                stream.getTracks().forEach(function (track) { track.stop(); });
                stream = null;
            }
            if (video) {
                video.srcObject = null;
                video.classList.add('nxs-is-hidden');
            }
            if (idleBox) {
                idleBox.classList.remove('nxs-is-hidden');
            }
            if (toggleLabel) {
                toggleLabel.textContent = 'Start Camera';
            }
        }

        async function scanFrame() {
            if (!scanning || !video || video.readyState < 2) {
                if (scanning) {
                    rafId = window.requestAnimationFrame(scanFrame);
                }
                return;
            }

            var detectedValue = null;

            if (nativeDetector) {
                try {
                    var barcodes = await nativeDetector.detect(video);
                    if (barcodes && barcodes.length > 0 && barcodes[0].rawValue) {
                        detectedValue = barcodes[0].rawValue;
                    }
                } catch (err) {
                    nativeDetector = null;
                }
            }

            if (!detectedValue && typeof window.jsQR === 'function' && ctx) {
                var vw = video.videoWidth;
                var vh = video.videoHeight;
                if (vw > 0 && vh > 0) {
                    canvas.width = vw;
                    canvas.height = vh;
                    ctx.drawImage(video, 0, 0, vw, vh);
                    var imageData = ctx.getImageData(0, 0, vw, vh);
                    var qrResult = window.jsQR(imageData.data, vw, vh, {
                        inversionAttempts: 'dontInvert'
                    });
                    if (qrResult && qrResult.data) {
                        detectedValue = qrResult.data;
                    }
                }
            }

            if (detectedValue) {
                var now = Date.now();
                if (detectedValue !== lastScannedCode || (now - lastScanTime) > 2500) {
                    lastScannedCode = detectedValue;
                    lastScanTime = now;
                    if (codeInput) {
                        codeInput.value = detectedValue;
                    }
                    setCameraStatus('QR detected: ' + detectedValue);
                    await submitCheckIn(detectedValue);
                }
            }

            if (scanning) {
                rafId = window.requestAnimationFrame(scanFrame);
            }
        }

        async function startCamera() {
            if (!navigator.mediaDevices || !navigator.mediaDevices.getUserMedia) {
                setCameraStatus('Camera API unavailable in this browser/context. Use manual check-in code below.');
                setFeedback(false, 'Camera access requires HTTPS or localhost on supported mobile/desktop browsers. Enter the check-in code manually.');
                return;
            }

            try {
                setCameraStatus('Requesting camera permission...');
                stream = await navigator.mediaDevices.getUserMedia({
                    video: {
                        facingMode: { ideal: 'environment' },
                        width: { ideal: 1280 },
                        height: { ideal: 720 }
                    },
                    audio: false
                });

                video.srcObject = stream;
                await video.play();
                video.classList.remove('nxs-is-hidden');
                if (idleBox) idleBox.classList.add('nxs-is-hidden');
                if (toggleLabel) toggleLabel.textContent = 'Stop Camera';
                scanning = true;
                setCameraStatus('Camera active. Point at participant QR code.');
                rafId = window.requestAnimationFrame(scanFrame);
            } catch (err) {
                stopCamera();
                setCameraStatus('Camera permission denied or unavailable. Use manual check-in code below.');
                setFeedback(false, 'Could not start camera. Please allow camera permission or type the booking reference manually.');
            }
        }

        if (toggleBtn) {
            toggleBtn.addEventListener('click', function () {
                if (scanning) {
                    stopCamera();
                    setCameraStatus('Camera stopped.');
                } else {
                    startCamera();
                }
            });
        }

        if (form) {
            form.addEventListener('submit', function (event) {
                event.preventDefault();
                submitCheckIn(codeInput ? codeInput.value : '');
            });
        }

        quickFillButtons.forEach(function (btn) {
            btn.addEventListener('click', function () {
                var code = btn.getAttribute('data-quick-code') || '';
                if (codeInput) {
                    codeInput.value = code;
                    codeInput.focus();
                }
            });
        });

        root.addEventListener('click', function (event) {
            var quickBtn = event.target.closest('[data-quick-checkin]');
            if (!quickBtn) return;
            var refCode = quickBtn.getAttribute('data-quick-checkin');
            if (refCode) {
                submitCheckIn(refCode);
            }
        });

        if (eventSearchInput && eventCards.length > 0) {
            eventSearchInput.addEventListener('input', function () {
                var term = (eventSearchInput.value || '').trim().toLowerCase();
                var visibleCount = 0;

                eventCards.forEach(function (card) {
                    var text = card.getAttribute('data-event-search-text') || '';
                    var match = !term || text.indexOf(term) !== -1;
                    card.classList.toggle('nxs-is-hidden', !match);
                    if (match) visibleCount++;
                });

                if (eventEmptyBox) {
                    eventEmptyBox.classList.toggle('nxs-is-hidden', visibleCount > 0);
                }
            });
        }

        window.addEventListener('pagehide', stopCamera);
    }

    function boot() {
        var scanners = document.querySelectorAll('[data-attendance-scanner]');
        scanners.forEach(initAttendanceScanner);
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', boot);
    } else {
        boot();
    }
})();
