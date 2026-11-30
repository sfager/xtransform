<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="text"/>
<xsl:template match="/"><xsl:apply-templates select="library/book" mode="short"/>|<xsl:apply-templates select="library/book[1]" mode="long"/>|<xsl:apply-templates select="library/book[1]"/></xsl:template>
<xsl:template match="book" mode="short"><xsl:value-of select="@id"/><xsl:text> </xsl:text></xsl:template>
<xsl:template match="book" mode="long"><xsl:value-of select="title"/><xsl:apply-templates select="author|price" mode="long"/></xsl:template>
<xsl:template match="author|price" mode="long"><xsl:text>,</xsl:text><xsl:value-of select="name()"/></xsl:template>
<xsl:template match="book">default</xsl:template>
</xsl:stylesheet>
