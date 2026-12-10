package local.desktopdeck.probe;

import android.graphics.Canvas;
import android.graphics.Paint;
import android.graphics.Path;
import android.graphics.RectF;

import java.util.Locale;

/** Draws the built-in vector symbols of action buttons. */
final class SymbolPainter {
    private SymbolPainter() {
    }

    static void draw(
            Canvas canvas,
            Paint p,
            RectF rect,
            String label,
            float cx,
            float cy,
            String name,
            int color) {
        if (name.equals("auto")) {
            String lower = label.toLowerCase(Locale.US);
            name =
                    lower.contains("discord") || lower.contains("chat")
                            ? "chat"
                            : lower.contains("browser")
                                    ? "globe"
                                    : lower.contains("explor") || lower.contains("document")
                                            ? "folder"
                                            : lower.contains("code")
                                                    ? "code"
                                                    : lower.contains("terminal")
                                                            ? "terminal"
                                                            : lower.contains("steam")
                                                                    ? "gamepad"
                                                                    : "app";
        }
        canvas.save();
        canvas.translate(cx, cy);
        p.setColor(color);
        p.setStyle(Paint.Style.STROKE);
        p.setStrokeWidth(2);
        p.setStrokeCap(Paint.Cap.ROUND);
        rect.set(-13, -11, 13, 11);
        if (name.equals("folder")) {
            Path path = new Path();
            path.moveTo(-13, -8);
            path.lineTo(-13, 10);
            path.lineTo(13, 10);
            path.lineTo(13, -7);
            path.lineTo(0, -7);
            path.lineTo(-4, -12);
            path.lineTo(-13, -12);
            path.close();
            canvas.drawPath(path, p);
            canvas.drawLine(-12, -4, 12, -4, p);
        } else if (name.equals("globe")) {
            canvas.drawCircle(0, 0, 13, p);
            rect.set(-6, -13, 6, 13);
            canvas.drawOval(rect, p);
            canvas.drawLine(-13, 0, 13, 0, p);
            canvas.drawLine(-11, -6, 11, -6, p);
            canvas.drawLine(-11, 6, 11, 6, p);
        } else if (name.equals("code")) {
            canvas.drawLine(-6, -8, -13, 0, p);
            canvas.drawLine(-13, 0, -6, 8, p);
            canvas.drawLine(6, -8, 13, 0, p);
            canvas.drawLine(13, 0, 6, 8, p);
            canvas.drawLine(3, -11, -3, 11, p);
        } else if (name.equals("terminal")) {
            canvas.drawRoundRect(rect, 3, 3, p);
            canvas.drawLine(-8, -5, -3, 0, p);
            canvas.drawLine(-3, 0, -8, 5, p);
            canvas.drawLine(1, 5, 8, 5, p);
        } else if (name.equals("chat")) {
            canvas.drawRoundRect(rect, 9, 9, p);
            canvas.drawLine(-8, 9, -11, 14, p);
            canvas.drawLine(-11, 14, -3, 11, p);
            canvas.drawCircle(-4, 0, 1, p);
            canvas.drawCircle(4, 0, 1, p);
        } else if (name.equals("gamepad")) {
            canvas.drawRoundRect(rect, 7, 7, p);
            canvas.drawLine(-9, 0, -2, 0, p);
            canvas.drawLine(-5, -4, -5, 4, p);
            canvas.drawCircle(6, -3, 1, p);
            canvas.drawCircle(9, 2, 1, p);
        } else {
            canvas.drawRoundRect(rect, 3, 3, p);
            canvas.drawLine(-12, -5, 12, -5, p);
        }
        p.setStyle(Paint.Style.FILL);
        canvas.restore();
    }
}
