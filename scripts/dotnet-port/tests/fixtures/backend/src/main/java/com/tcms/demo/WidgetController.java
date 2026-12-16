package com.tcms.demo;

import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PatchMapping;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

/**
 * Widgets. A Javadoc that looks like code:
 * {@code @GetMapping("/ghost")} and @DeleteMapping("/ghost") are prose, not mappings.
 */
@RestController
@RequestMapping("/api/v1")
public class WidgetController {

    static final String ITEM = "/widgets/{id}";

    // @PostMapping("/ghost") — a comment, not a mapping

    @GetMapping("/projects/{id}/widgets")
    public Object list() {
        return null;
    }

    @PatchMapping(path = ITEM, consumes = "application/json")
    public Object update() {
        return null;
    }

    @GetMapping(value = {"/widgets/a", "/widgets/b"})
    public Object either() {
        return null;
    }

    @GetMapping("/internal/ping")
    public Object ping() {
        return null;
    }
}
