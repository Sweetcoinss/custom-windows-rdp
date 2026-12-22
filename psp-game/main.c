/* Code Breakout - a tiny PSP homebrew written purely in code.
 * No external assets: every sprite, paddle, ball, brick and letter
 * below is drawn by math / a built-in 3x5 bitmap font. */
#include <pspkernel.h>
#include <pspdebug.h>
#include <pspdisplay.h>
#include <pspctrl.h>
#include <math.h>
#include <stdbool.h>
#include <string.h>

PSP_MODULE_INFO("Code Breakout", 0, 1, 1);
PSP_MAIN_THREAD_ATTR(THREAD_ATTR_USER);

#define SCREEN_W 480
#define SCREEN_H 272
#define STRIDE 512

#define COL_BLACK  0xFF0B0B14u
#define COL_WHITE  0xFFFFFFFFu
#define COL_PADDLE 0xFF33CCFFu
#define COL_BALL   0xFFFFE14Du
#define COL_PANEL  0xFF1A1A26u
#define COL_RED    0xFFFF3344u
#define COL_ORANGE 0xFFFF8831u
#define COL_YELLOW 0xFFFFDD33u
#define COL_GREEN  0xFF44DD66u
#define COL_BLUE   0xFF3388FFu

#define PADDLE_W 64
#define PADDLE_H 8
#define PADDLE_Y (SCREEN_H - 20)
#define BALL_R 6
#define BRICK_COLS 10
#define BRICK_ROWS 5
#define BRICK_W 42
#define BRICK_H 12
#define BRICK_GAP 4
#define BRICK_X0 12
#define BRICK_Y0 36

typedef enum { ST_READY = 0, ST_PLAYING, ST_OVER, ST_WIN } GameState;

static unsigned int __attribute__((aligned(16))) frame_a[STRIDE * SCREEN_H];
static unsigned int __attribute__((aligned(16))) frame_b[STRIDE * SCREEN_H];
static unsigned int *draw_fb = frame_a;
static unsigned int *show_fb = frame_b;

static int paddle_x;
static int ball_cx;
static int ball_cy;
static int ball_dx;
static int ball_dy;
static int score;
static int lives;
static GameState state;
static bool bricks[BRICK_ROWS][BRICK_COLS];
static SceCtrlData pad;
static SceCtrlData prev_pad;

/* ---------- exit callback (HOME button) ---------- */
static int exit_callback(int arg1, int arg2, void *common) {
    (void)arg1; (void)arg2; (void)common;
    sceKernelExitGame();
    return 0;
}

static int exit_thread(SceSize args, void *argp) {
    (void)args; (void)argp;
    int cbid = sceKernelCreateCallback("Exit Callback", exit_callback, NULL);
    if (cbid >= 0) {
        sceKernelRegisterExitCallback(cbid);
    }
    sceKernelSleepThreadCB();
    return 0;
}

/* ---------- drawing primitives (pure code) ---------- */
static void put_pixel(int x, int y, unsigned int colour) {
    if (x < 0 || x >= SCREEN_W || y < 0 || y >= SCREEN_H) return;
    draw_fb[y * STRIDE + x] = colour;
}

static void draw_rect(int x, int y, int w, int h, unsigned int colour) {
    for (int yy = y; yy < y + h; yy++) {
        for (int xx = x; xx < x + w; xx++) {
            put_pixel(xx, yy, colour);
        }
    }
}

static void draw_ball(int cx, int cy, int r, unsigned int colour) {
    for (int dy = -r; dy <= r; dy++) {
        int dx = (int)sqrtf((float)(r * r - dy * dy));
        draw_rect(cx - dx, cy + dy, dx * 2 + 1, 1, colour);
    }
}

/* 3x5 bitmap font, defined entirely in code. One row of 3 bits per glyph. */
static unsigned char glyph_row(char c, int row) {
    const char *g = NULL;
    switch (c) {
        case 'A': { static const char *const r[5] = {"010","101","111","101","101"}; g = r[row]; break; }
        case 'B': { static const char *const r[5] = {"110","101","110","101","110"}; g = r[row]; break; }
        case 'C': { static const char *const r[5] = {"011","100","100","100","011"}; g = r[row]; break; }
        case 'D': { static const char *const r[5] = {"110","101","101","101","110"}; g = r[row]; break; }
        case 'E': { static const char *const r[5] = {"111","100","110","100","111"}; g = r[row]; break; }
        case 'G': { static const char *const r[5] = {"011","100","101","101","011"}; g = r[row]; break; }
        case 'H': { static const char *const r[5] = {"101","101","111","101","101"}; g = r[row]; break; }
        case 'I': { static const char *const r[5] = {"111","010","010","010","111"}; g = r[row]; break; }
        case 'K': { static const char *const r[5] = {"101","101","110","101","101"}; g = r[row]; break; }
        case 'L': { static const char *const r[5] = {"100","100","100","100","111"}; g = r[row]; break; }
        case 'M': { static const char *const r[5] = {"101","111","111","101","101"}; g = r[row]; break; }
        case 'N': { static const char *const r[5] = {"101","111","111","111","101"}; g = r[row]; break; }
        case 'O': { static const char *const r[5] = {"010","101","101","101","010"}; g = r[row]; break; }
        case 'P': { static const char *const r[5] = {"110","101","110","100","100"}; g = r[row]; break; }
        case 'R': { static const char *const r[5] = {"110","101","110","101","101"}; g = r[row]; break; }
        case 'S': { static const char *const r[5] = {"011","100","010","001","110"}; g = r[row]; break; }
        case 'T': { static const char *const r[5] = {"111","010","010","010","010"}; g = r[row]; break; }
        case 'U': { static const char *const r[5] = {"101","101","101","101","111"}; g = r[row]; break; }
        case 'V': { static const char *const r[5] = {"101","101","101","101","010"}; g = r[row]; break; }
        case 'W': { static const char *const r[5] = {"101","101","101","111","111"}; g = r[row]; break; }
        case 'X': { static const char *const r[5] = {"101","101","010","101","101"}; g = r[row]; break; }
        case 'Y': { static const char *const r[5] = {"101","101","010","010","010"}; g = r[row]; break; }
        case '0': { static const char *const r[5] = {"111","101","101","101","111"}; g = r[row]; break; }
        case '1': { static const char *const r[5] = {"010","110","010","010","111"}; g = r[row]; break; }
        case '2': { static const char *const r[5] = {"111","001","111","100","111"}; g = r[row]; break; }
        case '3': { static const char *const r[5] = {"111","001","111","001","111"}; g = r[row]; break; }
        case '4': { static const char *const r[5] = {"101","101","111","001","001"}; g = r[row]; break; }
        case '5': { static const char *const r[5] = {"111","100","111","001","111"}; g = r[row]; break; }
        case '6': { static const char *const r[5] = {"111","100","111","101","111"}; g = r[row]; break; }
        case '7': { static const char *const r[5] = {"111","001","001","010","010"}; g = r[row]; break; }
        case '8': { static const char *const r[5] = {"111","101","111","101","111"}; g = r[row]; break; }
        case '9': { static const char *const r[5] = {"111","101","111","001","111"}; g = r[row]; break; }
        default:  { static const char *const r[5] = {"000","000","000","000","000"}; g = r[row]; break; }
    }
    unsigned char bits = 0;
    for (int i = 0; i < 3; i++) {
        if (g[i] == '1') bits |= (unsigned char)(1 << (2 - i));
    }
    return bits;
}

static int text_width(const char *s, int scale) {
    int len = (int)strlen(s);
    if (len == 0) return 0;
    return len * (3 * scale + 2) - 2;
}

static void draw_text(int x, int y, const char *s, int scale, unsigned int colour) {
    int cx = x;
    for (const char *p = s; *p; p++) {
        for (int row = 0; row < 5; row++) {
            unsigned char bits = glyph_row(*p, row);
            for (int col = 0; col < 3; col++) {
                if (bits & (1 << (2 - col))) {
                    draw_rect(cx + col * scale, y + row * scale, scale, scale, colour);
                }
            }
        }
        cx += 3 * scale + 2;
    }
}

static void draw_text_centred(int y, const char *s, int scale, unsigned int colour) {
    int x = (SCREEN_W - text_width(s, scale)) / 2;
    draw_text(x, y, s, scale, colour);
}

static void draw_number(int x, int y, int value, int digits, int scale, unsigned int colour) {
    int divisor = 1;
    for (int i = 1; i < digits; i++) divisor *= 10;
    for (int i = 0; i < digits; i++) {
        int digit = (value / divisor) % 10;
        char ch = (char)('0' + digit);
        draw_text(x, y, (char[]){ch, '\0'}, scale, colour);
        x += 3 * scale + 2;
        divisor /= 10;
    }
}

/* ---------- game state ---------- */
static void ball_on_paddle(void) {
    ball_cx = paddle_x + PADDLE_W / 2;
    ball_cy = PADDLE_Y - BALL_R - 1;
    ball_dx = 2;
    ball_dy = -2;
}

static void reset_game(void) {
    paddle_x = (SCREEN_W - PADDLE_W) / 2;
    score = 0;
    lives = 3;
    for (int r = 0; r < BRICK_ROWS; r++) {
        for (int c = 0; c < BRICK_COLS; c++) {
            bricks[r][c] = true;
        }
    }
    ball_on_paddle();
    state = ST_READY;
}

static int count_bricks(void) {
    int n = 0;
    for (int r = 0; r < BRICK_ROWS; r++)
        for (int c = 0; c < BRICK_COLS; c++)
            if (bricks[r][c]) n++;
    return n;
}

static void update_game(void) {
    bool cross_pressed = (pad.Buttons & PSP_CTRL_CROSS) && !(prev_pad.Buttons & PSP_CTRL_CROSS);
    bool start_pressed = (pad.Buttons & PSP_CTRL_START) && !(prev_pad.Buttons & PSP_CTRL_START);

    if (start_pressed) {
        reset_game();
        return;
    }

    if (pad.Buttons & PSP_CTRL_LEFT) paddle_x -= 5;
    if (pad.Buttons & PSP_CTRL_RIGHT) paddle_x += 5;
    if (pad.Lx < 100) paddle_x -= 4;
    if (pad.Lx > 156) paddle_x += 4;
    if (paddle_x < 0) paddle_x = 0;
    if (paddle_x > SCREEN_W - PADDLE_W) paddle_x = SCREEN_W - PADDLE_W;

    if (state == ST_READY) {
        ball_on_paddle();
        if (cross_pressed) state = ST_PLAYING;
        return;
    }
    if (state == ST_OVER || state == ST_WIN) {
        if (cross_pressed) reset_game();
        return;
    }

    /* playing */
    int prev_cx = ball_cx;
    int prev_cy = ball_cy;
    (void)prev_cx;
    ball_cx += ball_dx;
    ball_cy += ball_dy;

    if (ball_cx - BALL_R < 0) { ball_cx = BALL_R; ball_dx = -ball_dx; }
    if (ball_cx + BALL_R >= SCREEN_W) { ball_cx = SCREEN_W - BALL_R - 1; ball_dx = -ball_dx; }
    if (ball_cy - BALL_R < 0) { ball_cy = BALL_R; ball_dy = -ball_dy; }

    /* paddle bounce */
    if (ball_dy > 0 &&
        ball_cy + BALL_R >= PADDLE_Y && ball_cy + BALL_R <= PADDLE_Y + PADDLE_H + 4 &&
        ball_cx >= paddle_x - 2 && ball_cx <= paddle_x + PADDLE_W + 2) {
        int rel = ball_cx - (paddle_x + PADDLE_W / 2);
        int ndx = rel / 10;
        if (ndx < -3) ndx = -3;
        if (ndx > 3) ndx = 3;
        if (ndx == 0) ndx = (rel < 0) ? -1 : 1;
        ball_dx = ndx;
        ball_dy = -2;
        ball_cy = PADDLE_Y - BALL_R - 1;
    }

    /* bricks */
    for (int r = 0; r < BRICK_ROWS; r++) {
        for (int c = 0; c < BRICK_COLS; c++) {
            if (!bricks[r][c]) continue;
            int bx = BRICK_X0 + c * (BRICK_W + BRICK_GAP);
            int by = BRICK_Y0 + r * (BRICK_H + BRICK_GAP);
            if (ball_cx + BALL_R >= bx && ball_cx - BALL_R <= bx + BRICK_W &&
                ball_cy + BALL_R >= by && ball_cy - BALL_R <= by + BRICK_H) {
                bricks[r][c] = false;
                score += (BRICK_ROWS - r) * 10;
                if (prev_cy + BALL_R <= by || prev_cy - BALL_R >= by + BRICK_H) {
                    ball_dy = -ball_dy;
                } else {
                    ball_dx = -ball_dx;
                }
                if (count_bricks() == 0) state = ST_WIN;
                break;
            }
        }
        if (state == ST_WIN) break;
    }

    /* lost ball */
    if (state == ST_PLAYING && ball_cy - BALL_R > SCREEN_H) {
        lives--;
        if (lives <= 0) {
            state = ST_OVER;
        } else {
            ball_on_paddle();
            state = ST_READY;
        }
    }
}

static void render_game(void) {
    static const unsigned int row_colours[BRICK_ROWS] = {
        COL_RED, COL_ORANGE, COL_YELLOW, COL_GREEN, COL_BLUE
    };

    draw_rect(0, 0, SCREEN_W, SCREEN_H, COL_BLACK);

    /* bricks */
    for (int r = 0; r < BRICK_ROWS; r++) {
        for (int c = 0; c < BRICK_COLS; c++) {
            if (!bricks[r][c]) continue;
            int bx = BRICK_X0 + c * (BRICK_W + BRICK_GAP);
            int by = BRICK_Y0 + r * (BRICK_H + BRICK_GAP);
            draw_rect(bx, by, BRICK_W, BRICK_H, row_colours[r]);
            draw_rect(bx, by, BRICK_W, 2, COL_WHITE);
        }
    }

    /* paddle and ball */
    draw_rect(paddle_x, PADDLE_Y, PADDLE_W, PADDLE_H, COL_PADDLE);
    draw_ball(ball_cx, ball_cy, BALL_R, COL_BALL);

    /* HUD */
    draw_text(8, 8, "SCORE", 2, COL_WHITE);
    draw_number(76, 8, score, 4, 2, COL_YELLOW);
    draw_text(SCREEN_W - 118, 8, "LIVES", 2, COL_WHITE);
    draw_number(SCREEN_W - 34, 8, lives, 1, 2, COL_GREEN);

    if (state == ST_READY) {
        draw_text_centred(120, "CODE BREAKOUT", 3, COL_WHITE);
        draw_text_centred(180, "PRESS X TO LAUNCH", 2, COL_YELLOW);
    } else if (state == ST_OVER) {
        draw_rect(140, 108, 200, 62, COL_PANEL);
        draw_text_centred(118, "GAME OVER", 3, COL_RED);
        draw_text_centred(146, "PRESS X TO RETRY", 2, COL_WHITE);
    } else if (state == ST_WIN) {
        draw_rect(160, 108, 160, 62, COL_PANEL);
        draw_text_centred(118, "YOU WIN", 3, COL_GREEN);
        draw_text_centred(146, "PRESS X TO RETRY", 2, COL_WHITE);
    }
}

int main(int argc, char *argv[]) {
    (void)argc; (void)argv;

    int thid = sceKernelCreateThread("exit_thread", exit_thread, 0x11, 0x1000, 0, 0);
    if (thid >= 0) sceKernelStartThread(thid, NULL);

    sceCtrlInit(1);
    memset(&pad, 0, sizeof(pad));
    memset(&prev_pad, 0, sizeof(prev_pad));
    reset_game();

    sceDisplaySetFrameBuf(frame_a, STRIDE, PSP_DISPLAY_PIXEL_FORMAT_8888, PSP_DISPLAY_SETBUF_IMMEDIATE);
    draw_fb = frame_b;
    show_fb = frame_a;

    while (1) {
        sceDisplayWaitVblankStart();
        sceCtrlPeekBufferPositive(&pad, 1);
        update_game();
        render_game();
        sceDisplaySetFrameBuf(draw_fb, STRIDE, PSP_DISPLAY_PIXEL_FORMAT_8888, PSP_DISPLAY_SETBUF_NEXTFRAME);
        unsigned int *tmp = draw_fb;
        draw_fb = show_fb;
        show_fb = tmp;
        prev_pad = pad;
    }
    return 0;
}
