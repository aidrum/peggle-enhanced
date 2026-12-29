/* Decode the game's actual MO3 samples; loading the library/module alone can succeed with silence.
 * Link against the library being packaged. These are the stable libopenmpt C API declarations;
 * keeping the test independent of downloaded headers also tests the committed Android binaries.
 * Usage: tracker_decode <Content.Shared directory>
 */
#include <math.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

typedef struct openmpt_module openmpt_module;
extern const char *openmpt_get_string(const char *);
extern void openmpt_free_string(const char *);
extern openmpt_module *openmpt_module_create_from_memory2(const void *, size_t,
    void (*)(const char *, void *), void *, int (*)(int, void *), void *, int *, const char **, const void *);
extern void openmpt_module_destroy(openmpt_module *);
extern const char *openmpt_module_get_metadata(openmpt_module *, const char *);
extern int openmpt_module_set_repeat_count(openmpt_module *, int);
extern double openmpt_module_set_position_order_row(openmpt_module *, int, int);
extern size_t openmpt_module_read_interleaved_float_stereo(openmpt_module *, int, size_t, float *);

static int check(const char *root, const char *relative, int order) {
    char path[4096];
    snprintf(path, sizeof(path), "%s/%s", root, relative);
    FILE *input = fopen(path, "rb");
    if (!input) { fprintf(stderr, "Missing music: %s\n", path); return 1; }
    fseek(input, 0, SEEK_END);
    long length = ftell(input);
    rewind(input);
    void *data = length > 0 ? malloc((size_t)length) : NULL;
    if (!data || fread(data, 1, (size_t)length, input) != (size_t)length) {
        fclose(input); free(data); return 1;
    }
    fclose(input);
    int error = 0;
    openmpt_module *module = openmpt_module_create_from_memory2(data, (size_t)length,
        NULL, NULL, NULL, NULL, &error, NULL, NULL);
    free(data);
    if (!module) { fprintf(stderr, "Cannot decode %s: %d\n", path, error); return 1; }
    const char *warnings = openmpt_module_get_metadata(module, "warnings");
    int failed = warnings && strstr(warnings, "unsupported codec") != NULL;
    if (failed) fprintf(stderr, "%s: %s\n", path, warnings);
    openmpt_free_string(warnings);
    openmpt_module_set_repeat_count(module, 0);
    openmpt_module_set_position_order_row(module, order, 0);
    float pcm[2048];
    double energy = 0;
    for (int block = 0; block < 220; ++block) { /* About five seconds. */
        size_t frames = openmpt_module_read_interleaved_float_stereo(module, 44100, 1024, pcm);
        if (!frames) break;
        for (size_t i = 0; i < frames * 2; ++i) {
            if (!isfinite(pcm[i])) failed = 1;
            energy += (double)pcm[i] * pcm[i];
        }
    }
    openmpt_module_destroy(module);
    if (!(energy > 0.001)) failed = 1;
    printf("%s order %d: energy %.6f %s\n", relative, order, energy, failed ? "FAIL" : "OK");
    return failed;
}

int main(int argc, char **argv) {
    if (argc != 2) { fprintf(stderr, "Usage: tracker_decode <Content.Shared directory>\n"); return 2; }
    const char *features = openmpt_get_string("library_features");
    printf("libopenmpt: %s\n", features ? features : "unknown");
    int failed = !features || strstr(features, "-MP3") || strstr(features, "-VORBIS");
    openmpt_free_string(features);
    /* Every Deluxe level's six intensity sections, plus its menu and victory songs. */
    for (int order = 0; order <= 60; ++order)
        failed |= check(argv[1], "music/pc/PeggleBeats.mo3", order);
    failed |= check(argv[1], "music/pc/PeggleBeats.mo3", 62);
    for (int song = 1; song <= 10; ++song) {
        char relative[128];
        snprintf(relative, sizeof(relative), "music/nights/pc/%02d.mo3", song);
        /* Nights' intensity sections are the first six orders of each module. */
        for (int order = 0; order < 6; ++order) failed |= check(argv[1], relative, order);
    }
    return failed ? 1 : 0;
}
