(() => {
    const correction = document.querySelector("[data-presence-correction]");
    if (correction) {
        const kind = correction.elements.namedItem("kind");
        const update = () => {
            for (const [selector, hiddenFor] of [["[data-correction-in]", "CheckOut"], ["[data-correction-out]", "CheckIn"]]) {
                const group = correction.querySelector(selector);
                const input = group.querySelector("input");
                group.hidden = kind.value === hiddenFor;
                input.disabled = group.hidden;
                input.required = !group.hidden;
            }
        };
        kind.addEventListener("change", update);
        update();
    }

    const form = document.querySelector("[data-presence-capture]");
    if (!form) return;
    const checkIn = form.dataset.checkIn === "true";
    const video = form.querySelector("video");
    const preview = form.querySelector("img");
    const camera = form.querySelector("[data-camera]");
    const takePhoto = form.querySelector("[data-photo]");
    const submit = form.querySelector("[type=submit]");
    const status = form.querySelector("[data-capture-status]");
    let stream;
    let photo;
    let previewUrl;
    let busy = false;

    const show = (message) => { status.textContent = message; };
    const stopCamera = () => {
        stream?.getTracks().forEach(track => track.stop());
        stream = null;
        if (video) {
            video.srcObject = null;
            video.hidden = true;
        }
        if (takePhoto) takePhoto.hidden = true;
    };

    camera?.addEventListener("click", async () => {
        camera.disabled = true;
        submit.disabled = true;
        photo = null;
        preview.hidden = true;
        if (previewUrl) URL.revokeObjectURL(previewUrl);
        stopCamera();
        try {
            if (!navigator.mediaDevices?.getUserMedia) throw new Error();
            stream = await navigator.mediaDevices.getUserMedia({
                video: { facingMode: "user", width: { ideal: 1280 }, height: { ideal: 720 } },
                audio: false
            });
            video.srcObject = stream;
            video.hidden = false;
            await video.play();
            takePhoto.hidden = false;
            show("Posisikan wajah di kamera, lalu ambil foto.");
        } catch {
            stopCamera();
            show("Kamera tidak bisa dibuka. Periksa izin kamera dan coba lagi melalui HTTPS.");
        } finally {
            camera.disabled = false;
        }
    });

    takePhoto?.addEventListener("click", () => {
        if (!video.videoWidth || !video.videoHeight) return;
        const canvas = document.createElement("canvas");
        const scale = Math.min(1, 1280 / Math.max(video.videoWidth, video.videoHeight));
        canvas.width = Math.round(video.videoWidth * scale);
        canvas.height = Math.round(video.videoHeight * scale);
        canvas.getContext("2d").drawImage(video, 0, 0, canvas.width, canvas.height);
        camera.disabled = true;
        takePhoto.disabled = true;
        canvas.toBlob(blob => {
            camera.disabled = false;
            takePhoto.disabled = false;
            if (!blob) {
                show("Foto gagal diambil. Coba lagi.");
                return;
            }
            photo = blob;
            previewUrl = URL.createObjectURL(blob);
            preview.src = previewUrl;
            preview.hidden = false;
            stopCamera();
            camera.textContent = "Ambil Ulang";
            submit.disabled = false;
            show("Foto siap. Tekan tombol absensi untuk menyimpan foto dan lokasi.");
        }, "image/jpeg", 0.85);
    });

    form.addEventListener("submit", async (event) => {
        event.preventDefault();
        if (busy || !photo) return;
        if (!navigator.geolocation) {
            show("GPS tidak tersedia. Gunakan perangkat yang mendukung lokasi melalui HTTPS.");
            return;
        }
        busy = true;
        submit.disabled = true;
        if (camera) camera.disabled = true;
        show("Mengambil lokasi GPS...");
        try {
            const position = await new Promise((resolve, reject) => navigator.geolocation.getCurrentPosition(
                resolve, reject, { enableHighAccuracy: true, maximumAge: 0, timeout: 15000 }
            ));
            const data = new FormData(form);
            for (const field of ["latitude", "longitude", "accuracy"])
                data.set(field, String(position.coords[field]));
            data.set("photo", photo, checkIn ? "check-in.jpg" : "check-out.jpg");
            show("Menyimpan absensi...");
            const response = await fetch(form.action, { method: "POST", body: data, credentials: "same-origin" });
            const result = await response.json().catch(() => null);
            if (!response.ok || !result?.redirectUrl) {
                show(result?.error || "Absensi gagal disimpan. Muat ulang halaman dan coba lagi.");
                return;
            }
            window.location.assign(result.redirectUrl);
            return;
        } catch (error) {
            show(error?.code === 1 ? "Izin lokasi ditolak. Aktifkan izin lokasi lalu coba lagi." :
                "Lokasi atau koneksi tidak tersedia. Coba lagi.");
        } finally {
            busy = false;
            submit.disabled = false;
            if (camera) camera.disabled = false;
        }
    });
    window.addEventListener("pagehide", stopCamera);
    submit.disabled = true;
})();
