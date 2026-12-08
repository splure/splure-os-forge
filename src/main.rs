#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

mod background;
mod bundled;
#[cfg(test)]
mod catalog_check;
mod data;
mod engine;
mod gpu;
mod rpc;
mod scrollfx;
mod settings;
mod snow;
mod theme;
mod ui;
mod win;

fn main() -> eframe::Result<()> {
    bundled::extract();
    engine::system::cleanup_update();
    let mut viewport = eframe::egui::ViewportBuilder::default()
        .with_title("Splure OS Forge")
        .with_inner_size([1100.0, 740.0])
        .with_min_inner_size([880.0, 560.0])
        .with_decorations(false);
    if let Some(w) = settings::Settings::load().window {
        if w.w >= 400.0 && w.h >= 300.0 && w.x > -10000.0 && w.y > -10000.0 {
            viewport = viewport
                .with_position([w.x, w.y])
                .with_inner_size([w.w, w.h])
                .with_maximized(w.maximized);
        }
    }
    if let Ok(img) = image::load_from_memory(include_bytes!("../assets/splure.png")) {
        let img = img.to_rgba8();
        let (width, height) = img.dimensions();
        viewport = viewport.with_icon(eframe::egui::IconData {
            rgba: img.into_raw(),
            width,
            height,
        });
    }
    eframe::run_native(
        "Splure OS Forge",
        eframe::NativeOptions {
            viewport,
            ..Default::default()
        },
        Box::new(|cc| {
            theme::install(&cc.egui_ctx);
            Ok(Box::new(ui::ForgeApp::new(&cc.egui_ctx, cc.gl.as_ref())))
        }),
    )
}
