<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="xml" omit-xml-declaration="yes"/>
<xsl:template xmlns:a="urn:a" xmlns:b="urn:b" match="a:root"><out xmlns:z="urn:z" xmlns:a="urn:a"><xsl:apply-templates/></out></xsl:template>
<xsl:template xmlns:a="urn:a" match="a:item"><z:item xmlns:z="urn:z"><xsl:copy-of select="@*"/><xsl:value-of select="namespace-uri()"/>|<xsl:value-of select="name()"/></z:item></xsl:template>
<xsl:template match="plain"><p><xsl:copy-of select="namespace::*[name()='a']"/><xsl:value-of select="local-name()"/></p></xsl:template>
</xsl:stylesheet>
