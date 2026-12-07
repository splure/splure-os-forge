use eframe::egui::{
    self, pos2, vec2, Align, Color32, Context, FontFamily, FontId, Key, Painter, Pos2, Rect, Vec2,
};

pub fn clamp01(v: f32) -> f32 {
    v.clamp(0.0, 1.0)
}

pub fn ease(v: f32) -> f32 {
    1.0 - (1.0 - clamp01(v)).powi(3)
}

#[derive(Clone, Copy)]
pub struct Xf {
    pub origin: Pos2,
    pub scale: f32,
    pub dx: f32,
    pub dy: f32,
    pub alpha: f32,
}

impl Xf {
    pub fn identity() -> Self {
        Self {
            origin: Pos2::ZERO,
            scale: 1.0,
            dx: 0.0,
            dy: 0.0,
            alpha: 1.0,
        }
    }

    pub fn pt(&self, p: Pos2) -> Pos2 {
        self.origin + (p - self.origin) * self.scale + vec2(self.dx, self.dy)
    }

    pub fn rect(&self, r: Rect) -> Rect {
        Rect::from_min_max(self.pt(r.min), self.pt(r.max))
    }

    pub fn col(&self, c: Color32) -> Color32 {
        c.gamma_multiply(self.alpha)
    }
}

pub fn item_xf(rect: Rect, area: Rect, lag: f32, remaining: f32) -> Xf {
    let vh = area.height();
    let top = rect.min.y - area.min.y;
    let bot = rect.max.y - area.min.y;
    let bonus = (vh * 0.28 + 40.0 - remaining).max(0.0);
    let enter = ease((vh * (0.97 - lag) + bonus - top) / (vh * 0.28));
    let exit = if top >= 0.0 {
        1.0
    } else {
        ease(bot / rect.height().max(40.0))
    };
    let v = enter.min(exit);
    Xf {
        origin: pos2(rect.center().x, rect.min.y + rect.height() * 0.4),
        scale: 0.965 + 0.035 * v,
        dx: 0.0,
        dy: (1.0 - enter) * 40.0 - (1.0 - exit) * 26.0,
        alpha: v,
    }
}

pub struct Scroll {
    pub target: f32,
    pub cur: f32,
}

impl Scroll {
    pub fn new() -> Self {
        Self {
            target: 0.0,
            cur: 0.0,
        }
    }

    pub fn moving(&self) -> bool {
        self.target != self.cur
    }

    pub fn reset(&mut self) {
        self.target = 0.0;
        self.cur = 0.0;
    }

    pub fn update(&mut self, ctx: &Context, max: f32, vh: f32, dt: f32, hovered: bool) {
        let (wheel, pgdn, pgup, home, end, down, up) = ctx.input(|i| {
            (
                i.raw_scroll_delta.y,
                i.key_pressed(Key::PageDown),
                i.key_pressed(Key::PageUp),
                i.key_pressed(Key::Home),
                i.key_pressed(Key::End),
                i.key_pressed(Key::ArrowDown),
                i.key_pressed(Key::ArrowUp),
            )
        });
        let wheel = if hovered { wheel } else { 0.0 };
        let mut t = self.target - wheel * 1.6;
        if pgdn {
            t += vh * 0.9;
        }
        if pgup {
            t -= vh * 0.9;
        }
        if down {
            t += 70.0;
        }
        if up {
            t -= 70.0;
        }
        if home {
            t = 0.0;
        }
        if end {
            t = max;
        }
        self.target = t.clamp(0.0, max.max(0.0));

        let k = 1.0 - (1.0 - 0.14f32).powf(dt * 60.0);
        self.cur += (self.target - self.cur) * k;
        if (self.target - self.cur).abs() < 0.1 {
            self.cur = self.target;
        }
        self.cur = self.cur.clamp(0.0, max.max(0.0));
    }
}

pub fn font(size: f32, bold: bool) -> FontId {
    FontId::new(
        size,
        if bold {
            FontFamily::Name("bold".into())
        } else {
            FontFamily::Proportional
        },
    )
}

pub fn measure(p: &Painter, s: &str, size: f32, bold: bool, wrap: f32) -> Vec2 {
    p.layout(s.to_string(), font(size, bold), Color32::WHITE, wrap)
        .size()
}

pub fn text_h(p: &Painter, s: &str, size: f32, bold: bool, wrap: f32) -> f32 {
    measure(p, s, size, bold, wrap).y
}

pub struct Canvas<'a> {
    pub p: &'a Painter,
    pub xf: Xf,
}

impl<'a> Canvas<'a> {
    pub fn fill(&self, r: Rect, radius: f32, c: Color32) {
        self.p
            .rect_filled(self.xf.rect(r), radius * self.xf.scale, self.xf.col(c));
    }

    pub fn stroke(&self, r: Rect, radius: f32, w: f32, c: Color32) {
        self.p.rect_stroke(
            self.xf.rect(r),
            radius * self.xf.scale,
            egui::Stroke::new(w, self.xf.col(c)),
        );
    }

    pub fn circle(&self, c: Pos2, r: f32, col: Color32) {
        self.p
            .circle_filled(self.xf.pt(c), r * self.xf.scale, self.xf.col(col));
    }

    pub fn line(&self, a: Pos2, b: Pos2, w: f32, c: Color32) {
        self.p.line_segment(
            [self.xf.pt(a), self.xf.pt(b)],
            egui::Stroke::new(w * self.xf.scale, self.xf.col(c)),
        );
    }

    pub fn text(
        &self,
        pos: Pos2,
        anchor: Align,
        s: &str,
        size: f32,
        bold: bool,
        col: Color32,
        wrap: f32,
    ) -> Vec2 {
        let g = self.p.layout(
            s.to_string(),
            font(size * self.xf.scale, bold),
            self.xf.col(col),
            wrap * self.xf.scale,
        );
        let gs = g.size();
        let mut at = self.xf.pt(pos);
        match anchor {
            Align::Min => {}
            Align::Center => at.x -= gs.x / 2.0,
            Align::Max => at.x -= gs.x,
        }
        self.p.galley(at, g, col);
        gs / self.xf.scale
    }

    pub fn text_c(&self, c: Pos2, s: &str, size: f32, bold: bool, col: Color32) {
        let g = self.p.layout_no_wrap(
            s.to_string(),
            font(size * self.xf.scale, bold),
            self.xf.col(col),
        );
        let at = self.xf.pt(c) - g.size() / 2.0;
        self.p.galley(at, g, col);
    }

    pub fn icon(&self, c: Pos2, glyph: &str, size: f32, col: Color32) {
        let f = FontId::new(size * self.xf.scale, FontFamily::Name("icons".into()));
        let g = self
            .p
            .layout_no_wrap(glyph.to_string(), f, self.xf.col(col));
        let at = self.xf.pt(c) - g.size() / 2.0;
        self.p.galley(at, g, col);
    }
}
