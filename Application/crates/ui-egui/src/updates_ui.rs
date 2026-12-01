//! Update information for the self-hosted Inkstone distribution.
use crate::WordApp;

pub(crate) struct Runtime {
    pub(crate) manual_window_open: bool,
    /// How many times a test stub answered a check (see `stub_update_check`).
    #[cfg(all(test, not(target_arch = "wasm32")))]
    pub(crate) stub_calls: std::sync::Arc<std::sync::atomic::AtomicUsize>,
    #[cfg(all(test, not(target_arch = "wasm32")))]
    stub_check: bool,
}

impl Default for Runtime {
    fn default() -> Self {
        Self {
            manual_window_open: false,
            #[cfg(all(test, not(target_arch = "wasm32")))]
            stub_calls: Default::default(),
            #[cfg(all(test, not(target_arch = "wasm32")))]
            stub_check: false,
        }
    }
}

impl WordApp {
    /// Answers every update check locally instead of asking GitHub, so a test's result doesn't
    /// depend on the network or its rate limit (#7463).
    #[cfg(all(test, not(target_arch = "wasm32")))]
    pub(crate) fn stub_update_check(&mut self) {
        self.updates_rt.stub_check = true;
    }
    /// Updates are supplied by the operator of this Inkstone installation.
    #[cfg(not(target_arch = "wasm32"))]
    pub fn set_startup_update_check(&mut self, _on: bool) {}

    /// No self-update in hosted Inkstone builds; inherited AppImage env is ignored like upstream (#5653).
    #[cfg(not(target_arch = "wasm32"))]
    pub fn disable_self_update(&mut self) {}

    #[cfg(not(target_arch = "wasm32"))]
    pub fn start_pending_update(&mut self) {}
}

pub(crate) fn check(app: &mut WordApp) {
    #[cfg(all(test, not(target_arch = "wasm32")))]
    if app.updates_rt.stub_check {
        app.updates_rt
            .stub_calls
            .fetch_add(1, std::sync::atomic::Ordering::SeqCst);
    }
    app.updates_rt.manual_window_open = true;
}

pub(crate) fn run(_app: &mut WordApp) {}

pub(crate) fn tick(app: &mut WordApp, ctx: &egui::Context) {
    show(app, ctx);
}

pub(crate) fn show(app: &mut WordApp, ctx: &egui::Context) {
    if app.updates_rt.manual_window_open {
        let mut open = true;
        let mut close = false;
        egui::Window::new(tl!("Check for Updates"))
            .open(&mut open)
            .resizable(false)
            .collapsible(false)
            .anchor(egui::Align2::CENTER_CENTER, egui::vec2(0.0, 0.0))
            .show(ctx, |ui| {
                crate::rtl::root(ui, |ui| {
                    ui.label(tl!("Updates are managed by the operator of this Inkstone installation."));
                    if ui.button(tl!("Close")).clicked() {
                        close = true;
                    }
                });
            });
        if !open || close {
            app.updates_rt.manual_window_open = false;
        }
    }
}
