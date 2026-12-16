package com.tcms.demo;

import java.util.List;
import java.util.UUID;

/** Response shapes, nested the way the Java records nest. */
public record Widget(UUID id, String name, List<Part> parts) {

    public record Part(UUID id, Size size) {

        public enum Size { SMALL, LARGE }
    }

    record Unlisted(int count) {
    }
}
