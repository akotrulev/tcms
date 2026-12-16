package com.tcms.demo;

import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestMethod;
import org.springframework.web.bind.annotation.RestController;

@RestController
@RequestMapping("/api/v1/gadgets")
class GadgetController {

    @GetMapping
    Object list() {
        return null;
    }

    @PostMapping(consumes = "multipart/form-data")
    Object upload() {
        return null;
    }

    @RequestMapping(value = "/{gadgetId}/reset", method = RequestMethod.PUT)
    Object reset() {
        return null;
    }
}
