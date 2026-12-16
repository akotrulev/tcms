package com.tcms.demo;

import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.Id;
import jakarta.persistence.Table;
import java.util.UUID;

@Entity
@Table(name = "widget")
public class WidgetEntity {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id;

    /* @Column(name = "ghost") — commented out */

    @Column(name = "name", nullable = false)
    private String name;

    protected WidgetEntity() {
    }

    public void rename(String newName) {
        this.name = newName;
    }
}
